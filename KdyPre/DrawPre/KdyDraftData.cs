using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace DrawPre;

public sealed record DraftOptions
{
    public string ScriptName { get; init; } = "";
    public string Author { get; init; } = "MewDust";
    public string SkillFilter { get; init; } = "";
    public uint TerritoryOverride { get; init; }
    public bool IncludeMechanicStubs { get; init; } = true;
    public bool MarkAsIncomplete { get; init; } = true;
    public Guid ScriptGuid { get; init; } = Guid.NewGuid();
    public float RaidwideRadiusThreshold { get; init; } = 40;
    public string RaidwideSkillFilter { get; init; } = "";
    public bool SequentialRanges { get; init; } = true;
    public string GeometryRulesPath { get; init; } = "";
    public DraftSkillRule[] SkillRules { get; init; } = [];
}

public sealed record DraftCastWindow(int Segment, double StartMs, double EndMs)
{
    public string SourceId { get; init; } = "";
    public uint SourceDataId { get; init; }
    public bool Cancelled { get; init; }
    public string EndReason { get; init; } = "读条到期";
    public double? EffectAtMs { get; init; }
}

public sealed record DraftSkill
{
    public required ActionInfo Action { get; init; }
    public int Casts { get; init; }
    public int Effects { get; init; }
    public float[] CastSeconds { get; init; } = [];
    public float[] EffectExtraMs { get; init; } = [];
    public ShapeInfo[] Shapes { get; init; } = [];
    public string[] Anchors { get; init; } = [];
    public uint[] SourceDataIds { get; init; } = [];
    public uint[] Territories { get; init; } = [];
    public DraftCastWindow[] Windows { get; init; } = [];
    public byte[] OmenDelaysRaw { get; init; } = [];
    public int CastPositionSamples { get; init; }
    public int ExplicitPlayerTargetCasts { get; init; }
}

public sealed record DraftSession(string Label, uint[] Territories, DraftSkill[] Skills,
    uint[] MarkerIds, uint[] TetherIds, EntityInfo[] NpcTypes, bool Partial, string[] Notes)
{
    public EObjDraft[] EObjs { get; init; } = [];
    public DraftStatus[] Statuses { get; init; } = [];
    public DraftEnvironment[] Environments { get; init; } = [];
    public EnvironmentRangeLayout[] EnvironmentRanges { get; init; } = [];
    public AppearanceRange[] AppearanceRanges { get; init; } = [];
    public HelperRoleSummary[] Helpers { get; init; } = [];
    public RotationSequence[] RotationSequences { get; init; } = [];
    public GroundFireSequence[] GroundFireSequences { get; init; } = [];
    public DraftPhase[] Phases { get; init; } = [];
    public bool HasWeatherContext { get; init; }
    public CastFacingRelation[] CastFacingRelations { get; init; } = [];
}

// Bounded evidence per skill is kept for the entire session, independently of the recent-event UI.
public sealed class KdyDraftCapture
{
    private sealed class Skill(ActionInfo action)
    {
        public ActionInfo Action = action;
        public int Casts, Effects;
        public HashSet<float> Durations = [], ExtraMs = [];
        public HashSet<ShapeInfo> Shapes = [];
        public HashSet<string> Anchors = [];
        public HashSet<uint> DataIds = [], Territories = [];
        public List<DraftCastWindow> Windows = [];
        public HashSet<byte> OmenDelaysRaw = [];
        public int CastPositionSamples, ExplicitPlayerTargetCasts;
    }
    private readonly Dictionary<uint, Skill> skills = [];
    private readonly Dictionary<string, EntityInfo> actors = [];
    private readonly Dictionary<uint, EntityInfo> npcTypes = [];
    private sealed record ActiveCast(Skill Skill, uint Action, double StartMs, float Duration, int WindowIndex);
    private readonly Dictionary<(int Segment, string Source), ActiveCast> casts = [];
    private readonly HashSet<uint> markers = [], tethers = [];
    private readonly HashSet<string> notes = [];
    private string label = "ARR";
    private uint initialTerritory;
    private readonly EObjRangeTracker eobjs = new();
    private readonly MechanicCapture mechanics = new();
    private readonly RangeAssociationCapture associations = new();
    private readonly RotationSequenceCapture rotations = new();
    private readonly CastFacingCapture facings = new();
    private readonly GroundFireSequenceCapture groundFires = new();
    private readonly DraftPhaseCapture phases = new();
    public int SkillCount => skills.Count;
    public int EObjCount => eobjs.TypeCount;
    public int MechanicCount => mechanics.Count;
    public EObjDraft[] EObjSnapshot() => eobjs.Snapshot();

    public void Reset(string title, uint territory)
    {
        label = title; initialTerritory = territory;
        skills.Clear(); actors.Clear(); npcTypes.Clear(); casts.Clear(); markers.Clear(); tethers.Clear(); notes.Clear();
        eobjs.Reset();
        mechanics.Reset();
        associations.Reset();
        rotations.Reset();
        facings.Reset();
        groundFires.Reset();
        phases.Reset();
    }

    public EObjRangeEvidence[] Observe(TimelineEvent e)
    {
        // Reinterpret recorded Omen paths too, so pre-0.1.0.6 files need no new replay.
        if (e.Action is { CastType: 3 or 13 } original && string.IsNullOrEmpty(original.Shape.AngleBasis))
            e = e with { Action = OmenGeometry.Complete(original) };
        eobjs.ObserveEntity(e);
        mechanics.Observe(e);
        associations.Signal(e);
        facings.ObserveObject(e);
        if (e.Type == "SessionStart" && !string.IsNullOrWhiteSpace(e.Note)) label = e.Note;
        foreach (var entity in new[] { e.Entity, e.Source, e.Target })
        {
            if (entity == null) continue;
            if (Ids.Valid(Ids.Parse(entity.EntityId)))
            {
                var merged = entity;
                if (entity.KindRaw == 0 && actors.TryGetValue(entity.EntityId, out var prior))
                    merged = entity with { KindRaw = prior.KindRaw, OwnerId = entity.OwnerId != 0 ? entity.OwnerId : prior.OwnerId };
                actors[entity.EntityId] = merged;
            }
            if (entity.KindRaw != 1 && entity.DataId != 0) npcTypes[entity.DataId] = entity;
        }
        if (e.Type == "SegmentStart")
        {
            foreach (var cast in casts.Values)
                if (cast.WindowIndex >= 0 && cast.Skill.Windows[cast.WindowIndex].EffectAtMs == null)
                    cast.Skill.Windows[cast.WindowIndex] = cast.Skill.Windows[cast.WindowIndex] with
                        { Cancelled = true, EndReason = "分段切换，后续读条未追踪" };
            actors.Clear(); casts.Clear();
        }
        if (e.Type == "ImportTimebaseNote" && e.Note != null) notes.Add(e.Note);
        var now = e.EncounterMs ?? e.ReplayMs ?? e.ElapsedMs;
        var actorId = e.SourceId ?? e.Entity?.EntityId;
        if (e.Type is "CastCancel" or "EntityDespawnObserved" or "EObjRemoveObserved" && actorId != null)
            EndCast(e.Segment, actorId, now, e.Type);
        if (e.Type == "ObservationError") notes.Add("原始记录存在采集异常，须检查对应时间线。");
        if (e.Type == "TargetIcon" && e.Id.HasValue) markers.Add(e.Id.Value);
        if(e.Type is not ("StartCasting" or "ActionEffect")) rotations.Observe(e);
        if(e.Type is not ("StartCasting" or "ActionEffect")) groundFires.Observe(e);
        if(e.Type is not ("StartCasting" or "ActionEffect")) phases.Observe(e);
        if (e.Type.StartsWith("Tether", StringComparison.Ordinal) && e.Id.HasValue) tethers.Add(e.Id.Value);
        if (e.Type is not ("StartCasting" or "ActionEffect") || e.Action is not { ActionType: 1 } action) return [];
        if (e.SourceIsPlayer || action.IsPlayerAction || action.IsAutoAttack || IsNormalAttack(action) || IsPlayerOwned(e.SourceId, e.Source)) return [];
        associations.Cast(e);
        rotations.Observe(e);
        groundFires.Observe(e);
        phases.Observe(e);
        facings.ObserveCast(e);
        if (!skills.TryGetValue(action.Id, out var skill)) skills[action.Id] = skill = new(action);
        if (action.Found) skill.Action = action;
        if (e.TerritoryId > 0) skill.Territories.Add(e.TerritoryId);
        if (e.Source is { DataId: > 0 } source) skill.DataIds.Add(source.DataId);
        skill.Shapes.Add(action.Shape);
        if (e.Type == "StartCasting")
        {
            skill.Casts++;
            if(e.EffectPosition is {} point && float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z) && point.Vector.LengthSquared()>=.01f) skill.CastPositionSamples++;
            if(Ids.Valid(Ids.Parse(e.TargetId??"")) && e.SourceId!=e.TargetId && (e.TargetIsPlayer || e.Target?.KindRaw==1)) skill.ExplicitPlayerTargetCasts++;
            if (e.OmenDelayRaw.HasValue) skill.OmenDelaysRaw.Add(e.OmenDelayRaw.Value);
            if (e.CastSeconds is > 0 and <= 600 && float.IsFinite(e.CastSeconds.Value)) skill.Durations.Add(e.CastSeconds.Value);
            skill.Anchors.Add(Anchor(e));
            if (e.SourceId != null) EndCast(e.Segment, e.SourceId, now, "被同来源新读条替代");
            if (e.SourceId != null && e.CastSeconds is > 0 and <= 600 && float.IsFinite(e.CastSeconds.Value))
            {
                var index = skill.Windows.Count < 1024 ? skill.Windows.Count : -1;
                if (index >= 0) skill.Windows.Add(new(e.Segment, now, now + e.CastSeconds.Value * 1000)
                    { SourceId = e.SourceId, SourceDataId = e.Source?.DataId ?? 0 });
                casts[(e.Segment, e.SourceId)] = new(skill, action.Id, now, e.CastSeconds.Value, index);
            }
        }
        else
        {
            skill.Effects++;
            if (e.SourceId != null && casts.TryGetValue((e.Segment, e.SourceId), out var cast) && cast.Action == action.Id)
            {
                var extra = now - cast.StartMs - cast.Duration * 1000;
                // Early packets may belong to the previous use of this ID. They cannot
                // consume the current cast, just as runtime cleanup cannot cancel it.
                if (extra is >= -50 and <= 5000)
                {
                    casts.Remove((e.Segment, e.SourceId));
                    if (extra >= 0 && skill.ExtraMs.Count < 256) skill.ExtraMs.Add((float)Math.Round(extra));
                    if (cast.WindowIndex >= 0) skill.Windows[cast.WindowIndex] = skill.Windows[cast.WindowIndex] with { EffectAtMs = now };
                }
            }
        }
        return eobjs.Associate(e);
    }

    public DraftSession Snapshot(bool partial = false)
    {
        var rows = skills.Values.OrderBy(s => s.Action.Id).Select(s => new DraftSkill
        {
            Action = s.Action, Casts = s.Casts, Effects = s.Effects,
            CastSeconds = s.Durations.Order().ToArray(), EffectExtraMs = s.ExtraMs.Order().ToArray(),
            Shapes = s.Shapes.ToArray(), Anchors = s.Anchors.Order().ToArray(),
            SourceDataIds = s.DataIds.Order().ToArray(), Territories = s.Territories.Order().ToArray(),
            Windows = s.Windows.ToArray(),
            OmenDelaysRaw = s.OmenDelaysRaw.Order().ToArray(),
            CastPositionSamples=s.CastPositionSamples, ExplicitPlayerTargetCasts=s.ExplicitPlayerTargetCasts,
        }).ToArray();
        var territories = rows.SelectMany(s => s.Territories).Where(t => t > 0).Distinct().Order().ToArray();
        if (territories.Length == 0 && initialTerritory > 0) territories = [initialTerritory];
        if (mechanics.Truncated) notes.Add("机制汇总达到上限；完整事件仍以events.jsonl为准。");
        if (associations.Truncated) notes.Add("出现/环境与范围关联样本达到上限，提前范围仅基于已保留样本。");
        if (rotations.Truncated) notes.Add("连续旋转关联样本达到上限，旋转候选仅基于已保留样本。");
        if (facings.Truncated) notes.Add("读条朝向关联样本达到上限，朝向修正仅基于已保留样本。");
        if (groundFires.Truncated) notes.Add("步进地火样本达到上限，路径候选仅基于已保留的完整连续链。");
        if (phases.Truncated) notes.Add("天气分P样本达到上限；未记录的阶段不自动补全。");
        var entities=npcTypes.Values.Where(n => !IsPlayerOwned(n.EntityId,n)).OrderBy(n => n.DataId).ToArray();
        var environmentRanges=associations.Environments(); var appearanceRanges=associations.Appearances();
        return new(label, territories, rows, markers.Order().ToArray(), tethers.Order().ToArray(),
            entities, partial, notes.ToArray())
        { EObjs = eobjs.Snapshot(), Statuses = mechanics.Statuses(), Environments = mechanics.Environments(),
            EnvironmentRanges=environmentRanges,AppearanceRanges=appearanceRanges,RotationSequences=rotations.Snapshot(),CastFacingRelations=facings.Snapshot(),
            GroundFireSequences=groundFires.Snapshot(),
            Phases=phases.Snapshot(),
            HasWeatherContext=phases.HasWeatherContext,
            Helpers=HelperRoles.Build(entities,rows,environmentRanges,appearanceRanges) };
    }

    public static bool Matches(ActionInfo action, string filter)
    {
        var tokens = filter.Split([',', '，', ';', '；', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return tokens.Length == 0 || tokens.Any(token =>
            token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? uint.TryParse(token.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) && action.Id == hex
                : uint.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                    ? action.Id == id : action.NameZh.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsNormalAttack(ActionInfo a) => a.ActionCategoryId == 1 || a.NameZh.Trim() is
        "攻击" or "射击" or "自动攻击" or "自动射击" ||
        string.Equals(a.NameZh.Trim(), "Attack", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a.NameZh.Trim(), "Auto-attack", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(a.NameZh.Trim(), "Shot", StringComparison.OrdinalIgnoreCase);

    private bool IsPlayerOwned(string? id, EntityInfo? entity)
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < 8 && id != null && seen.Add(id); i++)
        {
            if (entity == null || entity.KindRaw == 0) entity = actors.GetValueOrDefault(id) ?? entity;
            if (entity?.KindRaw == 1) return true;
            if (entity == null || !Ids.Valid(entity.OwnerId)) break;
            id = Ids.Hex(entity.OwnerId); entity = null;
        }
        return false;
    }

    private static string Anchor(TimelineEvent e)
    {
        var observed = RangeAnchor.Resolve(e);
        return observed != "Unknown" ? observed : e.RangeAnchorHint is "Source" or "Target" ? e.RangeAnchorHint : "Unknown";
    }

    private void EndCast(int segment, string source, double now, string reason)
    {
        if (!casts.Remove((segment, source), out var cast) || cast.WindowIndex < 0) return;
        var window = cast.Skill.Windows[cast.WindowIndex];
        if (now < window.EndMs - 50) cast.Skill.Windows[cast.WindowIndex] = window with
            { EndMs = Math.Max(window.StartMs, now), Cancelled = true, EndReason = reason };
    }
}

public static class KdyDraftImport
{
    public static DraftSession Load(string input)
    {
        var path = Path.GetFullPath(input.Trim().Trim('"'));
        var folder = Directory.Exists(path) ? path : Path.GetDirectoryName(path)!;
        var events = Directory.Exists(path) || Path.GetFileName(path).Equals("session.json", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(folder, "events.jsonl") : path;
        if (!File.Exists(events)) throw new FileNotFoundException("需要所选记录目录中的 events.jsonl。", events);
        var privacy = new PlayerRecordFilter();
        // Discover player ownership first so older records also filter player-side
        // events regardless of order; keep NPC evidence and raw parameters intact.
        foreach(var line in File.ReadLines(events))
        {
            if(string.IsNullOrWhiteSpace(line)) continue;
            var item=JsonSerializer.Deserialize<TimelineEvent>(line,JsonFormat.Compact);
            if(item!=null) privacy.Remember(item);
        }
        var capture = new KdyDraftCapture();
        capture.Reset(privacy.ScrubText(Path.GetFileName(folder)), 0);
        var partial = true;
        var report = Path.Combine(folder, "session.json");
        if (File.Exists(report))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(report));
            var root = document.RootElement;
            var label = root.TryGetProperty("label", out var l) ? l.GetString() ?? "ARR" : "ARR";
            var territory = root.TryGetProperty("territoryId", out var t) ? t.GetUInt32() : 0;
            capture.Reset(privacy.ScrubText(label), territory);
            partial = root.TryGetProperty("detectedDataLoss", out var loss) && loss.GetBoolean();
        }
        var lineNumber = 0;
        var timebase = new ReplayTimebase();
        ClockStamp? playback = null;
        var migratedClock = false;
        foreach (var line in File.ReadLines(events))
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                var e = JsonSerializer.Deserialize<TimelineEvent>(line, JsonFormat.Compact)
                    ?? throw new JsonException("空事件");
                if(e.Playback != null) playback=e.Playback;
                if(e.EncounterMs == null)
                {
                    if(e.Type=="SegmentStart") timebase=new ReplayTimebase();
                    var reading=timebase.Read((long)e.ElapsedMs,e.ReplayMs.HasValue,e.ReplayMs??0,
                        playback?.Paused??false,playback?.Speed??1,playback?.RecordingTimestamp??0);
                    e=e with { EncounterMs=reading.TimeMs };
                    migratedClock=true;
                }
                if(privacy.Apply(e) is {} exported) capture.Observe(exported);
            }
            catch (JsonException ex) { throw new InvalidDataException($"记录第 {lineNumber} 行不是有效事件；请停止保存后重试。", ex); }
        }
        if(migratedClock) capture.Observe(new() { Type="ImportTimebaseNote",
            Note="旧记录的时序在导入内存中按观测时钟、回放倍速和可校准读数重建；未改写原文件，缺少暂停/倍速上下文的区段仍需核对。" });
        return capture.Snapshot(partial);
    }
}
