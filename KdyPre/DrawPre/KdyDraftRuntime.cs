using System.Text;

namespace DrawPre;

public static partial class KdyDraftGenerator
{
    private sealed record EObjPlan(EObjDraft Evidence, DraftPlan? Range, bool SpatialCandidate, byte[] States);

    private static Dictionary<uint,string> BuildWaveGroups(DraftPlan[] plans)
    {
        var parent=plans.ToDictionary(p=>p.Evidence.Action.Id,p=>p.Evidence.Action.Id);
        uint Root(uint id) { while(parent[id]!=id) id=parent[id]; return id; }
        for(var i=0;i<plans.Length;i++) for(var j=i+1;j<plans.Length;j++)
        {
            var a=plans[i]; var b=plans[j];
            if(!a.HasDrawing || !b.HasDrawing || a.DrawType!=b.DrawType || a.Radius!=b.Radius || a.Width!=b.Width || a.Length!=b.Length
                || a.InnerRadius!=b.InnerRadius || a.AngleDegrees!=b.AngleDegrees || a.Anchor!=b.Anchor
                || a.SnapshotPosition!=b.SnapshotPosition || a.FacingMode!=b.FacingMode
                || a.RotationOffsetDegrees!=b.RotationOffsetDegrees || a.Offset!=b.Offset) continue;
            if(!a.Evidence.SourceDataIds.Intersect(b.Evidence.SourceDataIds).Any()) continue;
            // Same-source casts replace one another; they are not simultaneous waves.
            // Require repeated, non-cancelled observations rather than a single coincidence.
            var matches=a.Evidence.Windows.Where(x=>!x.Cancelled && x.EffectAtMs.HasValue && x.SourceDataId>0 && x.SourceId.Length>0)
                .Where(x=>b.Evidence.Windows.Any(y=>!y.Cancelled && y.EffectAtMs.HasValue && x.Segment==y.Segment &&
                    x.SourceDataId==y.SourceDataId && y.SourceId.Length>0 && x.SourceId!=y.SourceId &&
                    Math.Abs(x.StartMs-y.StartMs)<=500 && Math.Min(x.EndMs,y.EndMs)>Math.Max(x.StartMs,y.StartMs) &&
                    Math.Abs(x.EndMs-y.EndMs)>=250 && Math.Abs(x.EndMs-y.EndMs)<=30000))
                .OrderBy(x=>x.Segment).ThenBy(x=>x.StartMs).ToArray();
            var support=0; var lastSegment=int.MinValue; var batchStart=double.NegativeInfinity;
            foreach(var match in matches)
                if(match.Segment!=lastSegment || match.StartMs-batchStart>1000)
                { support++; lastSegment=match.Segment; batchStart=match.StartMs; }
            if(support<2) continue;
            var ar=Root(a.Evidence.Action.Id); var br=Root(b.Evidence.Action.Id);
            parent[Math.Max(ar,br)]=Math.Min(ar,br);
        }
        var byId=plans.ToDictionary(p=>p.Evidence.Action.Id);
        return parent.Keys.ToDictionary(id=>id,id=>string.IsNullOrWhiteSpace(byId[id].WaveGroup) ? "Wave_"+Root(id) : "Manual_"+byId[id].WaveGroup!.Trim());
    }

    private static EObjPlan[] EObjPlans(DraftSession session,DraftOptions options) => session.EObjs.Select(e=>
    {
        var candidates=e.Ranges.Select(r=>r with { Action=OmenGeometry.Complete(r.Action) })
            .Where(r=>KdyDraftCapture.Matches(r.Action,options.SkillFilter)).ToArray();
        if(candidates.Length==0) return new EObjPlan(e,null,true,[]);
        // Nearby unrelated mechanics cannot broaden the active-state set of a direct link.
        if(candidates.Any(r=>r.DirectAssociation)) candidates=candidates.Where(r=>r.DirectAssociation).ToArray();
        var action=candidates[0].Action;
        // A DataId with different associated geometries is left as TODO instead of choosing one arbitrarily.
        if(candidates.Any(r=>r.Action.CastType!=action.CastType)) return new EObjPlan(e,null,true,[]);
        // EObj remains bound to its own lifecycle; only geometry corrections are shared.
        var eobjOptions=options with { SkillRules=options.SkillRules.Select(r=>r with { Anchor="Source",SnapshotPosition=false,FollowOwnerRotation=false,
            FacingMode="Cast",RotationOffsetDegrees=0,Offset=null,WaveGroup=null }).ToArray() };
        var p=Plan(new DraftSkill { Action=action,Casts=1,Anchors=["Source"],Shapes=candidates.Select(r=>r.Range).ToArray() },eobjOptions);
        return new EObjPlan(e,p,candidates.All(r=>!r.DirectAssociation),
            candidates.Where(r=>r.ActiveState.HasValue).Select(r=>r.ActiveState!.Value).Distinct().Order().ToArray());
    }).ToArray();

    private static void AppendRuntimeFields(StringBuilder b,DraftSession session,DraftOptions options)
    {
        b.AppendLine("    [UserSetting(\"分波显示：同组先显示最早结束的一波\")]");
        b.AppendLine($"    public bool SequentialRanges {{ get; set; }} = {(options.SequentialRanges?"true":"false")};");
        b.AppendLine("    [UserSetting(\"同波次读条结束时间容差（毫秒）\")] public int WaveToleranceMs { get; set; } = 150;");
        b.AppendLine("    [UserSetting(\"自动波次批次：起读时间窗口（毫秒）\")] public int WaveBatchWindowMs { get; set; } = 500;");
        b.AppendLine("    [UserSetting(\"启用直接关联的EObj范围候选\")] public bool EnableEObjRanges { get; set; } = true;");
        b.AppendLine("    [UserSetting(\"启用仅空间邻近关联的EObj范围（需先确认）\")] public bool EnableSpatialEObjRanges { get; set; } = false;");
        b.AppendLine("    private string _frameHandle = \"\";");
        b.AppendLine("    private double _lastNow = double.NaN;");
        b.AppendLine("    private ReplayTimebase _draftClock = new();");
        b.AppendLine("    private int _clockEpoch;");
        b.AppendLine("    private sealed class PendingAoe { public string Name; public string BaseGroup; public string Group; public double BatchStart; public double Start; public double End; public Action<int> Send; public bool Visible; public Func<float> Facing; public float LastFacing; }");
        b.AppendLine("    private readonly Dictionary<(ulong Source, uint Action), PendingAoe> _pending = new();");
        b.AppendLine("    private readonly Dictionary<ulong, string> _eobjDraws = new();");
        b.AppendLine("    private readonly HashSet<ulong> _endedEobjs = new();");
        b.AppendLine("    private sealed class EObjSpec { public uint Action { get; set; } public DrawTypeEnum Type { get; set; } public Vector2 Scale { get; set; } public float Inner { get; set; } public float Radian { get; set; } public byte[] States { get; set; } = Array.Empty<byte>(); public bool Spatial { get; set; } }");
        b.AppendLine("    private readonly Dictionary<uint, EObjSpec> _eobjSpecs = new()");
        b.AppendLine("    {");
        foreach(var ep in EObjPlans(session,options))
        {
            if(ep.Range is not {HasDrawing:true} p) continue;
            var scale=p.DrawType=="Rect" ? $"new Vector2({Float(p.Width!.Value)}, {Float(p.Length!.Value)})" : $"new Vector2({Float(p.Radius!.Value)})";
            b.AppendLine($"        [{ep.Evidence.Object.DataId}u] = new EObjSpec {{ Action = {p.Evidence.Action.Id}u, Type = DrawTypeEnum.{p.DrawType}, Scale = {scale}, Inner = {Float(p.InnerRadius??0)}, Radian = {Float(p.AngleDegrees.HasValue?p.AngleDegrees.Value*MathF.PI/180:MathF.PI*2)}, States = new byte[] {{ {string.Join(", ",ep.States)} }}, Spatial = {(ep.SpatialCandidate?"true":"false")} }},");
        }
        b.AppendLine("    };");
    }

    private static void AppendRuntimeMethods(StringBuilder b,DraftSession session,DraftOptions options)
    {
        foreach(var ep in EObjPlans(session,options))
        {
            var o=ep.Evidence.Object;
            b.AppendLine($"    // EObj数字DataId：{o.DataId}（0x{o.DataId:X}）；文字名称：{Comment(o.Name)}。");
            b.AppendLine($"    // 关联技能：{string.Join("；",ep.Evidence.Ranges.Select(r=>$"{r.Action.Id} {Comment(r.Action.NameZh)} [{r.Association}]").Distinct())}");
            b.AppendLine("    // EObj按物件存在及记录到的活动状态维护范围；不把HitboxRadius当作AOE半径，不用统一固定秒数销毁。");
            if(ep.Range is not {HasDrawing:true}) b.AppendLine("    // TODO：缺少明确范围/形状或被全场规则排除，仅生成物件入口。");
            if(ep.SpatialCandidate) b.AppendLine("    // 仅空间关联候选默认不显示；先核对该物件与技能的真实关系、激活状态和波次。");
            b.AppendLine($"    [ScriptMethod(name: \"EObj [{o.DataId}] 出现\", eventType: EventTypeEnum.ObjectChanged, eventCondition: [\"DataId:{o.DataId}\", \"Operate:Add\"])]");
            b.AppendLine($"    public void EObjAdd_{o.DataId}(Event ev, ScriptAccessory accessory) {{ lock (_gate) _endedEobjs.Remove(ev.SourceId); }}");
            b.AppendLine($"    [ScriptMethod(name: \"EObj [{o.DataId}] 结束清图\", eventType: EventTypeEnum.ObjectChanged, eventCondition: [\"DataId:{o.DataId}\", \"Operate:Remove\"])]");
            b.AppendLine($"    public void EObjRemove_{o.DataId}(Event ev, ScriptAccessory accessory) {{ lock (_gate) {{ _endedEobjs.Add(ev.SourceId); RemoveEObjLocked(ev.SourceId, accessory); }} }}");
        }
        b.AppendLine("""

    private static bool TrySnapshotPosition(ScriptAccessory accessory, ulong id, out Vector3 position)
    {
        if (id == 0 || id == 0xE0000000) { position = default; return false; }
        foreach (var obj in accessory.Data.Objects)
        {
            if (obj.Address == 0) continue;
            if (obj.GameObjectId != id && obj.EntityId != id) continue;
            position = obj.Position;
            return float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
        }
        position = default;
        return false;
    }

    private static bool TrySnapshotFacing(Event ev, ScriptAccessory accessory, string anchor, out float rotation)
    {
        rotation = 0;
        Vector3 origin;
        if (anchor == "EffectPosition") { if (!TryEventPosition(ev, accessory, out origin)) return false; }
        else if (!TrySnapshotPosition(accessory, anchor == "Target" ? ev.TargetId : ev.SourceId, out origin)) return false;
        if (!TrySnapshotPosition(accessory, ev.TargetId, out var target)) return false;
        var delta = target - origin;
        if (!float.IsFinite(delta.X) || !float.IsFinite(delta.Z) || delta.X * delta.X + delta.Z * delta.Z < .0001f) return false;
        rotation = MathF.Atan2(delta.X, delta.Z);
        return true;
    }

    private static bool TryEventPosition(Event ev, ScriptAccessory accessory, out Vector3 position)
    {
        position = ev.EffectPosition;
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z)) return false;
        if (position.LengthSquared() >= .01f) return true;
        return (TrySnapshotPosition(accessory, ev.SourceId, out var source) && Vector3.Distance(source, position) <= .5f)
            || (TrySnapshotPosition(accessory, ev.TargetId, out var target) && Vector3.Distance(target, position) <= .5f);
    }

    private static string SourceTypeKey(Event ev, ScriptAccessory accessory)
    {
        if (uint.TryParse(ev["SourceDataId"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dataId) && dataId > 0)
            return dataId.ToString(CultureInfo.InvariantCulture);
        foreach (var obj in accessory.Data.Objects)
            if (obj.Address != 0 && (obj.GameObjectId == ev.SourceId || obj.EntityId == ev.SourceId) && obj.DataId > 0)
                return obj.DataId.ToString(CultureInfo.InvariantCulture);
        return "Instance_" + ev.SourceId; // Unknown types cannot merge different actors.
    }

    private unsafe double DraftNowMs()
    {
        var r = FFXIVClientStructs.FFXIV.Client.Game.ContentsReplayManager.StaticAddressPointers.pInstance;
        var active = r != null && (r->PlaybackControls & FFXIVClientStructs.FFXIV.Client.Game.ContentsReplayPlaybackControl.InPlayback) != 0;
        var paused = active && (r->PlaybackControls & FFXIVClientStructs.FFXIV.Client.Game.ContentsReplayPlaybackControl.Paused) != 0;
        var reading = _draftClock.Read(Environment.TickCount64, active, active ? r->PositionMs : 0,
            paused, active ? r->PlaybackSpeed : 1, active ? r->Header.Timestamp : 0);
        if (reading.Epoch != _clockEpoch)
        {
            _clockEpoch = reading.Epoch;
            _pending.Clear(); _active.Clear(); _finished.Clear(); _eobjDraws.Clear(); _endedEobjs.Clear();
            ResetPreviewStateLocked();
            ResetDraftPhaseLocked();
            _accessory?.Method.RemoveDraw("^" + Prefix + ".*");
        }
        UpdateDraftPhaseLocked();
        return reading.TimeMs;
    }

    private void QueueAoeLocked(ulong source, uint action, string group, double now, int duration, int startDelay, Action<int> send, Func<float> facing = null)
    {
        var cohort = group.StartsWith("Manual_", StringComparison.Ordinal) ? group : "";
        var earliestStart = double.PositiveInfinity;
        if (cohort.Length == 0)
            foreach (var item in _pending.Values)
                if (item.BaseGroup == group && item.BatchStart <= now && now - item.BatchStart <= Math.Max(0, WaveBatchWindowMs) && item.BatchStart < earliestStart)
                { earliestStart = item.BatchStart; cohort = item.Group; }
        if (cohort.Length == 0) cohort = group + "_Batch_" + _serial;
        _pending[(source, action)] = new PendingAoe { Name = _active[(source, action)], BaseGroup = group, Group = cohort,
            BatchStart = double.IsPositiveInfinity(earliestStart) ? now : earliestStart, Start = now + Math.Max(0, startDelay),
            End = now + Math.Max(0, startDelay) + Math.Max(1, duration), Send = send, Facing = facing };
    }

    private void UpdateDraftFrame()
    {
        lock (_gate)
        {
            if (_disposed || _accessory == null) return;
            var now = DraftNowMs();
            if (!double.IsNaN(_lastNow) && now < _lastNow - 250)
            {
                _pending.Clear(); _active.Clear(); _finished.Clear(); _eobjDraws.Clear(); _endedEobjs.Clear();
                _accessory.Method.RemoveDraw("^" + Prefix + ".*");
                ResetPreviewStateLocked();
                ResetDraftPhaseLocked(); UpdateDraftPhaseLocked();
            }
            _lastNow = now;
            foreach (var key in new List<(ulong Source, uint Action)>(_pending.Keys))
                if (_pending[key].End <= now) ClearSkillLocked(key.Source, key.Action, _accessory);
            var earliest = new Dictionary<string, double>();
            foreach (var p in _pending.Values)
                if (!earliest.TryGetValue(p.Group, out var end) || p.End < end) earliest[p.Group] = p.End;
            foreach (var p in _pending.Values)
            {
                var show = EnableRanges && now >= p.Start && (!SequentialRanges || p.End <= earliest[p.Group] + Math.Max(0, WaveToleranceMs));
                if (!show && p.Visible) { _accessory.Method.RemoveDraw("^" + p.Name + "$"); p.Visible = false; }
                if (show && (!p.Visible || (p.Facing != null && Math.Abs(RotationDelta(p.Facing()-p.LastFacing))>.001f)))
                { if(p.Visible)_accessory.Method.RemoveDraw("^"+p.Name+"$");p.Send(Math.Max(1, (int)Math.Ceiling(p.End - now))); p.Visible = true; if(p.Facing!=null)p.LastFacing=p.Facing(); }
            }
            UpdateEObjRangesLocked(_accessory);
            UpdateEnvironmentRangesLocked(_accessory);
            UpdateAppearanceRangesLocked(_accessory);
            UpdateRotationRangesLocked(now,_accessory);
            UpdateCastFacings(now);
            UpdateGroundFireRangesLocked(now,_accessory);
        }
    }

    private unsafe void UpdateEObjRangesLocked(ScriptAccessory accessory)
    {
        var seen = new HashSet<ulong>();
        foreach (var obj in accessory.Data.Objects)
        {
            if ((byte)obj.ObjectKind != 7 || obj.Address == 0) continue;
            var id = obj.GameObjectId;
            seen.Add(id);
            if (_endedEobjs.Contains(id) || !EnableRanges || !EnableEObjRanges || !_eobjSpecs.TryGetValue(obj.DataId, out var spec) || !DraftSkillAllowed(spec.Action) || (spec.Spatial && !EnableSpatialEObjRanges))
            { RemoveEObjLocked(id, accessory); continue; }
            var state = ((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)obj.Address)->EventState;
            var active = spec.States.Length == 0;
            foreach (var allowed in spec.States) if (allowed == state) active = true;
            if (!active) { RemoveEObjLocked(id, accessory); continue; }
            if (_eobjDraws.ContainsKey(id)) continue;
            var dp = accessory.Data.GetDefaultDrawProperties();
            dp.Name = Prefix + "EObj_" + id.ToString("X");
            dp.Owner = id;
            dp.Scale = spec.Scale;
            dp.Radian = spec.Radian;
            if (spec.Type == DrawTypeEnum.Donut) dp.InnerScale = new Vector2(spec.Inner);
            dp.Color = accessory.Data.DefaultDangerColor;
            dp.Delay = 0;
            dp.DestoryAt = int.MaxValue; // 生命周期由物件移除/退出已记录活动状态逐帧控制，非固定持续秒数。
            _eobjDraws[id] = dp.Name;
            accessory.Method.SendDraw(DrawModeEnum.Default, spec.Type, dp);
        }
        foreach (var id in new List<ulong>(_eobjDraws.Keys)) if (!seen.Contains(id)) RemoveEObjLocked(id, accessory);
        foreach (var id in new List<ulong>(_endedEobjs)) if (!seen.Contains(id)) _endedEobjs.Remove(id);
    }

    private void RemoveEObjLocked(ulong id, ScriptAccessory accessory)
    {
        if (_eobjDraws.TryGetValue(id, out var name)) { _eobjDraws.Remove(id); accessory.Method.RemoveDraw("^" + name + "$"); }
    }

    private void ClearSkillLocked(ulong source, uint action, ScriptAccessory accessory)
    {
        _pending.Remove((source, action));
        if (_active.TryGetValue((source, action), out var name)) { _active.Remove((source, action)); accessory.Method.RemoveDraw("^" + name + "$"); }
    }

    [ScriptMethod(name: "同来源新技能替代清图", eventType: EventTypeEnum.StartCasting, userControl: false)]
    public void ReplaceDraftCast(Event ev, ScriptAccessory accessory)
    {
        lock (_gate)
        {
            if (_disposed) return;
            DraftNowMs();
            HandoffPreviewLocked(ev.ActionId, ev.SourceId, accessory);
            if (_groundFireRuns.TryGetValue(ev.SourceId, out var fire) && fire.Spec.Seed != ev.ActionId) ClearGroundFireLocked(ev.SourceId, accessory);
            foreach (var key in new List<(ulong Source, uint Action)>(_active.Keys))
                if (key.Source == ev.SourceId && key.Action != ev.ActionId) ClearSkillLocked(key.Source, key.Action, accessory);
        }
    }

    [ScriptMethod(name: "取消读条清图", eventType: EventTypeEnum.CancelAction, userControl: false)]
    public void CancelDraftCast(Event ev, ScriptAccessory accessory)
    {
        lock (_gate)
        {
            ClearRotationLocked(ev.SourceId,accessory);
            ClearGroundFireLocked(ev.SourceId,accessory);
            HandoffPreviewLocked(ev.ActionId,ev.SourceId,accessory);
            if (ev.ActionId > 0) ClearSkillLocked(ev.SourceId, ev.ActionId, accessory);
            else foreach (var key in new List<(ulong Source, uint Action)>(_active.Keys)) if (key.Source == ev.SourceId) ClearSkillLocked(key.Source, key.Action, accessory);
        }
    }

    [ScriptMethod(name: "来源移除清图", eventType: EventTypeEnum.RemoveCombatant, userControl: false)]
    public void RemoveDraftActor(Event ev, ScriptAccessory accessory)
    {
        lock (_gate)
        {
            ClearRotationLocked(ev.SourceId,accessory); _rotationMarkers.Remove(ev.SourceId);
            ClearGroundFireLocked(ev.SourceId,accessory);
            ClearPreviewLinksLocked(ev.SourceId,0,true);
            HandoffPreviewLocked(0,ev.SourceId,accessory);
            if (_appearanceDrawn.Remove(ev.SourceId,out var appearance)) accessory.Method.RemoveDraw("^" + appearance + "$" );
            _appearanceEnded.Add(ev.SourceId);
            UpdateEnvironmentRangesLocked(accessory);
            foreach (var key in new List<(ulong Source, uint Action)>(_active.Keys)) if (key.Source == ev.SourceId) ClearSkillLocked(key.Source, key.Action, accessory);
            _endedEobjs.Add(ev.SourceId); RemoveEObjLocked(ev.SourceId, accessory);
        }
    }
""");
        using var stream=typeof(KdyDraftGenerator).Assembly.GetManifestResourceStream("DrawPre.ReplayTimebase.cs")
            ?? throw new InvalidOperationException("缺少草稿回放时钟模板。");
        using var reader=new StreamReader(stream);
        var clockSource=reader.ReadToEnd();
        var declaration=clockSource.IndexOf("internal sealed class ReplayTimebase",StringComparison.Ordinal);
        if(declaration<0) throw new InvalidOperationException("草稿回放时钟模板不完整。");
        b.AppendLine(clockSource[declaration..].Replace("internal sealed class ReplayTimebase","private sealed class ReplayTimebase",StringComparison.Ordinal));
    }
}
