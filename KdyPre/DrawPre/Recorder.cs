using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using NativeCharacter = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;

namespace DrawPre;

internal sealed class Recorder
{
    private sealed class Tracked(nint address, EntityInfo info)
    {
        public nint Address = address;
        public EntityInfo Info = info;
        public long LastPositionMs;
        public byte? LastEObjState = info.EventState;
        public Dictionary<(uint, uint), StatusState> Statuses = [];
    }
    private sealed record StatusState(uint Id, uint Source, ushort Param, float Remaining);
    private readonly IObjectTable objects;
    private readonly Func<uint> territoryId;
    private readonly IActionCatalog catalog;
    private readonly CaptureIngress ingress;
    private readonly Configuration config;
    private readonly Dictionary<string, Tracked> live = [];
    private readonly Dictionary<string, EntityInfo> latest = [];
    private readonly Dictionary<string, EntityInfo> allEntities = [];
    private readonly Dictionary<(string, uint), (uint Id, string Target)> tethers = [];
    private readonly Dictionary<(byte, uint), SkillSummary> skills = [];
    private readonly Queue<TimelineEvent> recent = [];
    private readonly KdyDraftCapture draft = new();
    private readonly PlayerRecordFilter privacy;
    private SessionWriter? writer;
    private SessionClock? clock;
    private ClockStamp? start;
    private ClockStamp? playbackContext;
    private long sessionCounter, sequence, entityCounter, nextScan;
    private long droppedStart, failuresStart, processingFailures;
    private uint territory;
    private bool sawReplay;
    private string label = "";
    private (uint Territory, uint Map, byte Weather)? lastMapWeather;
    public bool IsRecording => writer != null;
    public bool SawReplay => sawReplay;
    public string LastDirectory { get; private set; } = "";
    public long EventCount => sequence;
    public long SkillRevision { get; private set; }
    public string SuggestedTitle(ClockStamp? stamp)=>catalog.DutyName(stamp?.ContentFinderId??0,territoryId());
    public string Label=>label;
    public long Dropped => ingress.Dropped - droppedStart + (writer?.Dropped ?? 0);
    public long ProcessingFailures => processingFailures;
    public string? DiskError => writer?.Error?.Message;
    public int EntityCount => allEntities.Count;
    public int LiveEntityCount => live.Values.Count(t=>!privacy.IsPlayerSide(t.Info));
    public IReadOnlyCollection<SkillSummary> Skills => skills.Values;
    public IEnumerable<TimelineEvent> Recent => recent.Reverse();
    public int DraftSkillCount => draft.SkillCount;
    public int DraftEObjCount => draft.EObjCount;
    public int DraftMechanicCount => draft.MechanicCount;
    public EObjDraft[] EObjSnapshot() => draft.EObjSnapshot();
    private long nextHelperSnapshot;
    private HelperRoleSummary[] helperSnapshot=[];
    public HelperRoleSummary[] HelperSnapshot(bool refresh=false)
    {
        if(refresh||Environment.TickCount64>=nextHelperSnapshot)
        { nextHelperSnapshot=Environment.TickCount64+1000; helperSnapshot=draft.Snapshot(IsRecording).Helpers; }
        return helperSnapshot;
    }
    public DraftSession CreateDraftSnapshot()
    {
        Drain();
        return draft.Snapshot(IsRecording || Dropped > 0 || processingFailures > 0);
    }
    public List<(string Directory, Task Task)> Saves { get; } = [];
    public void ReportFailure() => processingFailures++;

    public void ClearCurrent()
    {
        if(IsRecording)throw new InvalidOperationException("请先结束当前采集再清空。");
        ingress.Activate(0);
        while(ingress.TryRead(out _)) { }
        live.Clear();latest.Clear();allEntities.Clear();tethers.Clear();skills.Clear();recent.Clear();privacy.Reset();
        draft.Reset("",0);helperSnapshot=[];nextHelperSnapshot=0;
        LastDirectory="";start=playbackContext=null;clock=null;label="";territory=0;sawReplay=false;
        sequence=entityCounter=nextScan=processingFailures=SkillRevision=0;
        lastMapWeather=null;
        droppedStart=ingress.Dropped;failuresStart=0;
        // Retain save tasks and the monotonically increasing ingress generation.
        // Old writers finish independently; old native callbacks cannot enter a new session.
    }

    public Recorder(IObjectTable objects, Func<uint> territoryId, IActionCatalog catalog, CaptureIngress ingress, Configuration config)
    {
        this.objects = objects; this.territoryId = territoryId; this.catalog = catalog; this.ingress = ingress; this.config = config;
        privacy = new(CurrentEntity);
    }

    public void Start(string root, string sessionLabel, ClockStamp stamp, long nativeFailures)
    {
        if (IsRecording) return;
        if(ExportNames.IsDefault(sessionLabel))sessionLabel=SuggestedTitle(stamp);
        privacy.Reset();
        RememberObjects();
        sessionLabel = privacy.ScrubText(sessionLabel);
        stamp = privacy.ScrubClock(stamp);
        var output = new SessionWriter(root, sessionLabel);
        live.Clear(); latest.Clear(); allEntities.Clear(); tethers.Clear(); skills.Clear(); recent.Clear();
        writer = output; LastDirectory = output.DirectoryPath; start = stamp; clock = new(stamp);
        clock.Observe(stamp);
        label = sessionLabel; territory = territoryId(); sawReplay = stamp.InReplay;
        draft.Reset(label, territory);
        nextHelperSnapshot=0; helperSnapshot=[];
        sequence = entityCounter = nextScan = processingFailures = SkillRevision = 0;
        droppedStart = ingress.Dropped; failuresStart = nativeFailures;
        ingress.Activate(++sessionCounter);
        playbackContext = stamp;
        lastMapWeather=null;
        Emit(stamp, new() { Type = "SessionStart", Note = sessionLabel, Playback = stamp });
        ObserveMapWeather(stamp);
        Poll(stamp, true);
    }

    public void Update(ClockStamp stamp)
    {
        Drain();
        if (!IsRecording) return;
        CheckClock(stamp);
        sawReplay |= stamp.InReplay;
        ObserveMapWeather(stamp);
        if (playbackContext is not { } previous || previous.InReplay != stamp.InReplay ||
            previous.RecordingTimestamp != stamp.RecordingTimestamp || previous.Speed != stamp.Speed || previous.Paused != stamp.Paused ||
            previous.ReplayUnitScale != stamp.ReplayUnitScale || previous.TimebaseEpoch != stamp.TimebaseEpoch)
        {
            playbackContext = stamp;
            Emit(stamp, new() { Type = "ReplayContext", Playback = stamp });
        }
        if (stamp.MonotonicMs >= nextScan)
        {
            nextScan = stamp.MonotonicMs + 100;
            Poll(stamp, false);
        }
    }

    public void Drain()
    {
        while (ingress.TryRead(out var raw))
        {
            if (raw.SessionId != ingress.SessionId || !IsRecording) continue;
            try { Process(raw); }
            catch (Exception ex)
            {
                processingFailures++;
                Emit(raw.Stamp, new() { Type = "ObservationError", Note = ex.ToString() });
            }
        }
    }

    public void Mark(ClockStamp stamp, string note)
    {
        if (IsRecording) Emit(stamp, new() { Type = "UserMark", Note = note });
    }

    public void Stop(string reason, ClockStamp stamp, long nativeFailures, Dictionary<string, string> capabilities)
    {
        if (writer == null || start == null) return;
        // Stop native admission first, but drain events accepted for this exact generation.
        var id = ingress.SessionId;
        ingress.Activate(0);
        while (ingress.TryRead(out var raw))
        {
            if (raw.SessionId != id) continue;
            try { Process(raw); } catch { processingFailures++; }
        }
        Emit(stamp, new() { Type = "SessionStop", Note = reason });
        var draftReport = draft.Snapshot();
        var report = new SessionReport
        {
            Label = privacy.ScrubText(label), Start = privacy.ScrubClock(start), End = privacy.ScrubClock(stamp), TerritoryId = territory, StopReason = reason,
            EventCount = sequence, CaptureDropped = ingress.Dropped - droppedStart,
            ObservationFailures = nativeFailures - failuresStart + processingFailures,
            Capabilities = new(capabilities), Skills = skills.Values.ToArray(),
            Entities = allEntities.Values.Select(privacy.ExportEntity).Where(e=>e!=null).Cast<EntityInfo>().ToArray(),
            EObjs = draftReport.EObjs, Statuses = draftReport.Statuses, Environments = draftReport.Environments,
            Helpers = draftReport.Helpers, EnvironmentRanges=draftReport.EnvironmentRanges, AppearanceRanges=draftReport.AppearanceRanges,
            RotationSequences=draftReport.RotationSequences,
            GroundFireSequences=draftReport.GroundFireSequences, Phases=draftReport.Phases,
            HasWeatherContext=draftReport.HasWeatherContext,
            CastFacingRelations=draftReport.CastFacingRelations,
        };
        Saves.Add((writer.DirectoryPath, writer.Complete(report)));
        writer = null;
    }

    private void CheckClock(ClockStamp stamp)
    {
        if (clock?.Observe(stamp) is not { } reason) return;
        live.Clear(); latest.Clear(); tethers.Clear();
        lastMapWeather=null;
        Emit(stamp, new() { Type = "SegmentStart", Note = reason + "；实体/状态/连线缓存重建" });
        nextScan = 0;
    }

    private void ObserveMapWeather(ClockStamp stamp)
    {
        if (!stamp.InReplay || stamp.MapId is not > 0 || stamp.WeatherId is not > 0) return;
        var context=(territoryId(),stamp.MapId.Value,stamp.WeatherId.Value);
        if(context.Item1==0 || lastMapWeather==context)return;
        lastMapWeather=context;
        Emit(stamp,new() {Type="MapWeatherContext",Playback=stamp,Note=$"地图ID {context.Item2}；天气ID {context.Item3}；同地图天气变化作为下一P"});
    }

    private void Process(RawObservation r)
    {
        CheckClock(r.Stamp);
        sawReplay |= r.Stamp.InReplay;
        var sid = Ids.Hex(r.Source);
        var tid = Ids.Valid(r.Target) ? Ids.Hex(r.Target) : null;
        latest.TryGetValue(sid, out var source);
        EntityInfo MergeNative(EntityInfo native)
        {
            latest.TryGetValue(native.EntityId,out var cached);
            var merged=native with { Key=cached?.Key??"",GameObjectId=cached?.GameObjectId,
                Name=cached?.Name??"",NameId=cached?.NameId??0,Kind=cached?.Kind??"" };
            latest[native.EntityId]=merged;
            return merged;
        }
        if(r.SourceEntity!=null) source=MergeNative(r.SourceEntity);
        if(r.TargetEntity!=null) MergeNative(r.TargetEntity);
        if (r.SourcePosition != null || r.SourceRotation != null || r.SourceHitbox != null || r.SourceKindRaw != null || r.SourceOwnerId != null)
            source = (source ?? new() { EntityId = sid }) with
            {
                Position = r.SourcePosition ?? source?.Position,
                Rotation = r.SourceRotation ?? source?.Rotation ?? 0,
                HitboxRadius = r.SourceHitbox ?? source?.HitboxRadius,
                KindRaw = r.SourceKindRaw ?? source?.KindRaw ?? 0,
                OwnerId = r.SourceOwnerId ?? source?.OwnerId ?? 0,
                Observation = r.SourceEntity!=null ? "原生回调即时对象快照+包内朝向" : r.Type == "ActionEffect" ? "原生技能效果回调来源快照" : "对象缓存+读条包朝向",
                ObservedUtc = r.Stamp.Utc, ObservedReplayMs = r.Stamp.ReplayMs,
            };
        if (r.Type is "StartCasting" or "ActionEffect")
        {
            if (IsPlayerSource(r.Source, source)) return;
            var info = catalog.Get(r.ActionType, r.ActionId, source?.HitboxRadius);
            if (info.IsPlayerAction || info.IsAutoAttack) return;
            if (!skills.TryGetValue((r.ActionType, r.ActionId), out var stat))
            {
                stat = new(catalog.Get(r.ActionType, r.ActionId)) { FirstMs = clock!.Elapsed(r.Stamp) };
                skills[(r.ActionType, r.ActionId)] = stat;
            }
            if (r.Type == "StartCasting") stat.Casts++;
            else { stat.EffectPackets++; stat.TargetEntries += r.Targets?.Count ?? 0; }
            stat.LastMs = clock!.Elapsed(r.Stamp); stat.SourceIds.Add(sid);
            stat.ObserveShape(info.Shape);
            SkillRevision++;
            Emit(r.Stamp, new()
            {
                Type = r.Type, SourceId = sid, TargetId = tid, Source = source, Target = Resolve(tid),
                Action = info, SpellId = r.SpellId, CastSeconds = r.CastSeconds, OmenDelayRaw = r.OmenDelayRaw,
                PacketSourceRotation=r.SourceRotation,SourceObjectRotation=r.SourceEntity?.Rotation,
                GlobalSequence = r.GlobalSequence, EffectPosition = r.EffectPosition,
                PositionBasis = r.Type == "StartCasting" ? "读条包压缩坐标，可能为占位值" : "原生技能效果回调目标位置，可能为占位值",
                Targets = r.Targets,
            });
        }
        else if (r.Entity is { } entity)
        {
            if (entity.Name.Length == 0 && entity.NameId != 0) entity = entity with { Name = catalog.NpcName(entity.NameId) };
            entity = entity with { Key = $"P{++entityCounter}", ObservedUtc = r.Stamp.Utc, ObservedReplayMs = r.Stamp.ReplayMs };
            privacy.Remember(entity);
            var playerSide = privacy.IsPlayerSide(entity);
            latest[entity.EntityId] = entity;
            if(!playerSide) allEntities[entity.Key] = entity;
            Emit(r.Stamp, new() { Type = r.Type, SourceId = entity.EntityId, Entity = entity, Parameters = r.Parameters });
            if (r.Parameters is { Length: >= 2 } p && (r.Type is "NpcSpawnPacket" or "PlayerSpawnPacket") && p[0] != 0 && Ids.Valid(p[1]))
                Tether(r.Stamp, entity.EntityId, 0, p[0], Ids.Hex(p[1]), "TetherSpawnSnapshot", null);
        }
        else if (r.Type == "ActorControl" && r.Parameters is { Length: >= 4 } p)
        {
            var common = new TimelineEvent { Type = "ActorControl", SourceId = sid, Source = source, TargetId = tid,
                Category = r.Category, Parameters = p, NativeIsRecorded = r.NativeIsRecorded };
            switch (r.Category)
            {
                case 15:
                    Emit(r.Stamp, common with { Type = "CastCancel", Note = "取消读条原始参数" });
                    break;
                case 409:
                case 413:
                    Emit(r.Stamp, common with { Type = r.Category == 409 ? "EObjStateControl" : "EObjAnimationControl" });
                    break;
                case 34:
                    Emit(r.Stamp, common with { Type = "TargetIcon", Id = p[0], TargetId = sid,
                        Target = source, Note = "原始头标 ID；不按首次头标减偏移；param2 保留于 parameters" });
                    break;
                case 35:
                    Tether(r.Stamp, sid, p[0], p[1], Ids.Hex(p[2]), "Tether", p, r.Category, r.NativeIsRecorded);
                    break;
                case 47:
                    tethers.Remove((sid, p[0]), out var old);
                    Emit(r.Stamp, common with { Type = "TetherRemove", Id = p[1] != 0 ? p[1] : old.Id == 0 ? null : old.Id,
                        Slot = p[0], TargetId = old.Target, Target = Resolve(old.Target),
                        Note = old.Target == null ? "未观察到此前建立；不猜测连线另一端" : "按来源和槽位关联此前连线" });
                    break;
                default:
                    Emit(r.Stamp, common);
                    break;
            }
        }
        else Emit(r.Stamp, new() { Type = r.Type, SourceId = sid, Parameters = r.Parameters, Environment = r.Environment });
    }

    private EntityInfo? Resolve(string? id) => id != null && latest.TryGetValue(id, out var entity) ? entity : null;

    private EntityInfo? CurrentEntity(ulong id)
    {
        if(!Ids.Valid(id)) return null;
        var obj=objects.SearchById(id) ?? (id<=uint.MaxValue ? objects.SearchByEntityId((uint)id) : null);
        if(obj==null) return Resolve(Ids.Hex(id));
        return new() {EntityId=Ids.Hex(obj.EntityId),GameObjectId=Ids.Hex(obj.GameObjectId),
            KindRaw=(byte)obj.ObjectKind,OwnerId=obj.OwnerId,Name=obj.Name.TextValue,Position=Point.From(obj.Position)};
    }

    private void RememberObjects()
    {
        foreach(var obj in objects)
            privacy.Remember(new EntityInfo {EntityId=Ids.Hex(obj.EntityId),GameObjectId=Ids.Hex(obj.GameObjectId),
                KindRaw=(byte)obj.ObjectKind,OwnerId=obj.OwnerId,Name=(byte)obj.ObjectKind==1 ? obj.Name.TextValue : ""});
    }

    private bool IsPlayerSource(uint id, EntityInfo? cached)
    {
        var seen = new HashSet<uint>();
        for (var depth = 0; depth < 8 && Ids.Valid(id) && seen.Add(id); depth++)
        {
            // ARR can remap player EntityIds; classify by object kind/ownership, never ID ranges.
            var current = objects.SearchByEntityId(id);
            var kind = current != null ? (byte)current.ObjectKind : cached?.KindRaw;
            if (kind == 1) return true;
            id = current?.OwnerId ?? cached?.OwnerId ?? 0;
            cached = Resolve(Ids.Hex(id));
        }
        return false;
    }

    private void Tether(ClockStamp stamp, string source, uint slot, uint id, string target, string type, uint[]? parameters,
        uint? category = null, bool? recorded = null)
    {
        tethers[(source, slot)] = (id, target);
        Emit(stamp, new() { Type = type, SourceId = source, TargetId = target, Id = id, Slot = slot,
            Source = Resolve(source), Target = Resolve(target), Parameters = parameters, Category = category, NativeIsRecorded = recorded });
    }

    private unsafe void Poll(ClockStamp stamp, bool initial)
    {
        RememberObjects();
        var seen = new HashSet<string>();
        foreach (var obj in objects)
        {
            if (obj.Address == 0) continue;
            var identity = Ids.Hex(obj.GameObjectId);
            seen.Add(identity);
            var fresh = !live.TryGetValue(identity, out var tracked) || tracked.Address != obj.Address || tracked.Info.DataId != obj.BaseId;
            var info = new EntityInfo
            {
                EntityId = Ids.Hex(obj.EntityId), GameObjectId = identity, DataId = obj.BaseId,
                Name = obj.Name.TextValue, Kind = obj.ObjectKind.ToString(), KindRaw = (byte)obj.ObjectKind,
                SubKind = obj.SubKind, ObjectIndex = obj.ObjectIndex, OwnerId = obj.OwnerId,
                Position = Point.From(obj.Position), Rotation = obj.Rotation, HitboxRadius = obj.HitboxRadius,
                Targetable = obj.IsTargetable, Dead = obj.IsDead, TargetId = Ids.Hex(obj.TargetObjectId),
                Observation = "对象表100ms采样",
                ObservedUtc = stamp.Utc, ObservedReplayMs = stamp.ReplayMs,
            };
            if (info.IsEObj)
            {
                var nativeObject = (FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)obj.Address;
                info = info with { LayoutId = nativeObject->LayoutId, GimmickId = nativeObject->GimmickId,
                    EventState = nativeObject->EventState, ModelScale = nativeObject->Scale };
            }
            var playerSide=privacy.IsPlayerSide(info);
            if (fresh)
            {
                if (tracked != null) Emit(stamp, new() { Type = "EntityDespawnObserved", Entity = tracked.Info, Note = "同对象标识被新实例复用" });
                info = info with { Key = $"E{++entityCounter}" };
                tracked = new(obj.Address, info);
                live[identity] = tracked;
                Emit(stamp, new() { Type = info.IsEObj ? initial ? "EObjInitial" : "EObjSpawnObserved" : initial ? "EntityInitial" : "EntitySpawnObserved", Entity = info });
            }
            else info = info with { Key = tracked!.Info.Key };
            if (Ids.Valid(obj.EntityId)) latest[info.EntityId] = info;
            if(!playerSide) allEntities[info.Key] = info;
            if (!fresh && info.IsEObj && tracked!.LastEObjState != info.EventState)
                Emit(stamp, new() { Type = "EObjStateChanged", Entity = info, Parameters = [(uint)(tracked.LastEObjState ?? 0), (uint)(info.EventState ?? 0)] });
            tracked!.LastEObjState = info.EventState;
            if (!playerSide && !fresh && config.RecordPositions && stamp.MonotonicMs - tracked!.LastPositionMs >= config.PositionIntervalMs && Changed(tracked.Info, info))
            {
                Emit(stamp, new() { Type = info.IsEObj ? "EObjUpdate" : "EntityUpdate", Entity = info });
                tracked.LastPositionMs = stamp.MonotonicMs;
                tracked.Info = info;
            }
            else if (fresh || !config.RecordPositions || playerSide) tracked!.Info = info;

            if (obj is not IBattleChara battle) continue;
            if (config.RecordStatuses) PollStatuses(stamp, tracked!, battle);
            var native = (NativeCharacter*)obj.Address;
            var nativeTethers = native->Vfx.Tethers;
            for (uint slot = 0; slot < nativeTethers.Length; slot++)
            {
                var t = nativeTethers[(int)slot];
                var key = (info.EntityId, slot);
                if (t.Id != 0 && Ids.Valid(t.TargetId.Id))
                {
                    var target = Ids.Hex(t.TargetId.Id);
                    if (!tethers.TryGetValue(key, out var old) || old != (t.Id, target))
                        Tether(stamp, info.EntityId, slot, t.Id, target, "TetherObserved", null);
                }
                else if (tethers.Remove(key, out var old))
                    Emit(stamp, new() { Type = "TetherRemoveObserved", SourceId = info.EntityId, TargetId = old.Target,
                        Id = old.Id, Slot = slot, Note = "对象表采样观察到连线消失" });
            }
        }
        foreach (var key in live.Keys.Where(k => !seen.Contains(k)).ToArray())
        {
            var old = live[key].Info;
            Emit(stamp, new() { Type = old.IsEObj ? "EObjRemoveObserved" : "EntityDespawnObserved", Entity = old, Note = "本轮对象表已不存在，时间精度约100ms" });
            live.Remove(key);
        }
    }

    private void PollStatuses(ClockStamp stamp, Tracked tracked, IBattleChara actor)
    {
        var current = new Dictionary<(uint, uint), StatusState>();
        foreach (var status in actor.StatusList)
        {
            if (status.StatusId == 0) continue;
            var key = (status.StatusId, status.SourceId);
            var state = new StatusState(status.StatusId, status.SourceId, status.Param, status.RemainingTime);
            current[key] = state;
            if (!tracked.Statuses.TryGetValue(key, out var prior)) Write("StatusAddObserved", state);
            else if (state.Param != prior.Param || state.Remaining > prior.Remaining + 1f) Write("StatusRefreshObserved", state);
        }
        foreach (var (key, state) in tracked.Statuses)
            if (!current.ContainsKey(key)) Write("StatusRemoveObserved", state);
        tracked.Statuses = current;

        void Write(string type, StatusState state) => Emit(stamp, new()
        {
            Type = type, SourceId = Ids.Hex(state.Source), TargetId = tracked.Info.EntityId,
            Target = tracked.Info, Id = state.Id, Parameters = [state.Param], StatusRemainingSeconds = state.Remaining,
            Note = catalog.StatusName(state.Id) + "；状态不自动等同于点名",
        });
    }

    private static bool Changed(EntityInfo a, EntityInfo b) => a.Position != b.Position ||
        MathF.Abs(a.Rotation - b.Rotation) > .001f || a.Targetable != b.Targetable || a.Dead != b.Dead ||
        a.TargetId != b.TargetId || a.HitboxRadius != b.HitboxRadius || a.Name != b.Name || a.EventState != b.EventState || a.ModelScale != b.ModelScale;

    private void Emit(ClockStamp stamp, TimelineEvent e)
    {
        if (writer == null || clock == null) return;
        var exported=privacy.Apply(e);
        if(exported==null) return;
        e=exported;
        e = e with { Sequence = ++sequence, Segment = clock.Segment, ElapsedMs = clock.Elapsed(stamp), ReplayMs = stamp.ReplayMs, EncounterMs = stamp.EncounterMs,
            Utc = stamp.Utc, TerritoryId = territoryId(), MapId=e.MapId??stamp.MapId, WeatherId=e.WeatherId??stamp.WeatherId };
        var ranges = writer.Write(e) ? draft.Observe(e) : [];
        recent.Enqueue(e);
        while (recent.Count > 600) recent.Dequeue();
        foreach (var range in ranges) Emit(stamp,new() { Type = "EObjRange", Entity = range.Object,
            Action = range.Action, EObjRange = range, Note = range.Note });
    }
}
