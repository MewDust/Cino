using System.Text;

namespace DrawPre;

public static partial class KdyDraftGenerator
{
    private static DraftPlan PreviewPlan(ActionInfo action,DraftOptions options) => Plan(new DraftSkill
        {Action=action,Casts=1,Anchors=["Source"],Shapes=[action.Shape]},options);

    private static void AppendPreviewFields(StringBuilder b,DraftSession session,DraftOptions options)
    {
        // Recorded arena layouts are valid only in their recorded territory.
        var territory=session.Territories.Distinct().ToArray();
        bool Scope(uint id)=>territory.Length==1 && territory[0]==id && (options.TerritoryOverride==0 || options.TerritoryOverride==id);
        bool Compatible(ActionInfo action,uint dataId)
        {
            var observed=session.Skills.FirstOrDefault(s=>s.Action.Id==action.Id);
            if(observed==null || !Plan(observed,options).HasDrawing) return false;
            var rule=options.SkillRules.FirstOrDefault(r=>r.Enabled && r.ActionId==action.Id);
            return rule==null || (rule.Anchor is null or "Source" or "EffectPosition" && !rule.SnapshotPosition && !rule.FollowOwnerRotation &&
                rule.FacingMode is null or "Cast" && rule.RotationOffsetDegrees==0 && rule.Offset==null &&
                (rule.SourceDataIds.Length==0 || rule.SourceDataIds.Contains(dataId)));
        }
        var layouts=session.EnvironmentRanges.Where(p=>Scope(p.TerritoryId) && Compatible(p.Action,p.SourceDataId) && KdyDraftCapture.Matches(p.Action,options.SkillFilter) && PreviewPlan(p.Action,options).HasDrawing).ToArray();
        var appearances=session.AppearanceRanges.Where(p=>Scope(p.TerritoryId) && Compatible(p.Action,p.DataId) &&
            (!options.SequentialRanges || p.MaxLeadMs-p.MinLeadMs<=500) && KdyDraftCapture.Matches(p.Action,options.SkillFilter) && PreviewPlan(p.Action,options).HasDrawing).ToArray();
        b.AppendLine("    [UserSetting(\"按本场已关联的显现/激活信号提前绘制范围\")] public bool EnableAppearanceRanges { get; set; } = true;");
        b.AppendLine("    private sealed class PreviewShape { public DrawTypeEnum Type { get; set; } public Vector2 Scale { get; set; } public float Inner { get; set; } public float Radian { get; set; } }");
        b.AppendLine("    private sealed class PreviewLink { public uint Id { get; set; } public uint SourceData { get; set; } public uint TargetData { get; set; } public Vector3 SourcePosition { get; set; } public Vector3 TargetPosition { get; set; } }");
        b.AppendLine("    private readonly Dictionary<(ulong Source, ulong Target, uint Id), PreviewLink> _previewLinks = new();");
        b.AppendLine("    private sealed class EnvironmentLayoutSpec { public uint Scope { get; set; } public uint Action { get; set; } public byte[] Indices { get; set; } = Array.Empty<byte>(); public uint[] States { get; set; } = Array.Empty<uint>(); public Dictionary<byte,uint> Resolution { get; set; } = new(); public (Vector3 Position, float Rotation)[] Cells { get; set; } = Array.Empty<(Vector3, float)>(); public PreviewShape Shape { get; set; } public PreviewLink[] Helpers { get; set; } = Array.Empty<PreviewLink>(); }");
        b.AppendLine("    private readonly Dictionary<uint, Dictionary<byte, uint>> _environmentState = new();");
        b.AppendLine("    private readonly Dictionary<(uint Scope, uint Action), int> _environmentDrawn = new();");
        b.AppendLine("    private readonly Dictionary<(uint Scope, uint Action), double> _environmentHandoffUntil = new();");
        b.AppendLine("    private readonly HashSet<(uint Scope, uint Action)> _environmentSuppressed = new();");
        b.AppendLine("    private readonly HashSet<(uint Scope, uint Action)> _helperInvalidated = new();");
        b.AppendLine("    private readonly Dictionary<ulong, string> _appearanceDrawn = new();");
        b.AppendLine("    private readonly HashSet<ulong> _appearanceEnded = new();");
        string Shape(DraftPlan p) => $"new PreviewShape {{ Type = DrawTypeEnum.{p.DrawType}, Scale = {(p.DrawType=="Rect"?$"new Vector2({Float(p.Width!.Value)}, {Float(p.Length!.Value)})":$"new Vector2({Float(p.Radius!.Value)})")}, Inner = {Float(p.InnerRadius??0)}, Radian = {Float(p.AngleDegrees.HasValue?p.AngleDegrees.Value*MathF.PI/180:MathF.PI*2)} }}";
        b.AppendLine("    // 仅采用本场明确记录的完整环境信号组合与对应空间模板；未见组合或冲突组合不外推。");
        b.AppendLine("    private readonly EnvironmentLayoutSpec[] _environmentLayouts = new EnvironmentLayoutSpec[]"); b.AppendLine("    {");
        foreach(var layout in layouts)
        {
            var p=PreviewPlan(layout.Action,options);
            b.AppendLine($"        // 数字技能ID {layout.Action.Id}；文字技能ID {Comment(Name(layout.Action))}；本场{layout.Samples}批，显现信号比短读条早{Math.Round(layout.LeadMs)}ms。坐标来自本场信号组合，不是通用场地模板。");
            string Vector(Point p)=>$"new Vector3({Float(p.X)}, {Float(p.Y)}, {Float(p.Z)})";
            b.AppendLine($"        new() {{ Scope = {layout.EventId}u, Action = {layout.Action.Id}u, Indices = new byte[] {{ {string.Join(", ",layout.Conditions.Select(c=>c.Index))} }}, States = new uint[] {{ {string.Join(", ",layout.Conditions.Select(c=>c.State+"u"))} }}, Resolution = new Dictionary<byte,uint> {{ {string.Join(", ",layout.ResolutionConditions.Select(c=>$"[{c.Index}] = {c.State}u"))} }}, Shape = {Shape(p)}, Helpers = new PreviewLink[] {{");
            foreach(var helper in layout.Helpers) b.AppendLine($"            new() {{ Id = {helper.Id}u, SourceData = {helper.SourceDataId}u, TargetData = {helper.TargetDataId}u, SourcePosition = {Vector(helper.SourcePosition)}, TargetPosition = {Vector(helper.TargetPosition)} }},");
            b.AppendLine("        }, Cells = new (Vector3, float)[] {");
            foreach(var c in layout.Cells) b.AppendLine($"            (new Vector3({Float(c.Position.X)}, {Float(c.Position.Y)}, {Float(c.Position.Z)}), {Float(c.Rotation)}),");
            b.AppendLine("        } },");
        }
        b.AppendLine("    };");
        b.AppendLine("    private readonly Dictionary<uint, (uint Action, PreviewShape Shape)> _appearanceSpecs = new()"); b.AppendLine("    {");
        foreach(var appearance in appearances.GroupBy(p=>p.DataId).Where(g=>g.Select(p=>p.Action.Id).Distinct().Count()==1).Select(g=>g.First()))
        {
            b.AppendLine($"        // 实体DataId {appearance.DataId} → 数字技能ID {appearance.Action.Id}（{Comment(Name(appearance.Action))}）；直接来源/出现位置关联{appearance.Samples}次，提前{Math.Round(appearance.MinLeadMs)}—{Math.Round(appearance.MaxLeadMs)}ms。");
            b.AppendLine($"        [{appearance.DataId}u] = ({appearance.Action.Id}u, {Shape(PreviewPlan(appearance.Action,options))}),");
        }
        b.AppendLine("    };");
    }

    private static void AppendPreviewMethods(StringBuilder b)
    {
        b.AppendLine("""

    private void ResetPreviewStateLocked()
    {
        _environmentState.Clear(); _environmentDrawn.Clear(); _environmentSuppressed.Clear(); _environmentHandoffUntil.Clear();
        _helperInvalidated.Clear();
        _previewLinks.Clear();
        _appearanceDrawn.Clear(); _appearanceEnded.Clear(); ResetRotationStateLocked(); _groundFireRuns.Clear();
    }

    private static bool TryPreviewNumber(string text, HashSet<uint> expected, out uint value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        var candidates = new HashSet<uint>();
        if (uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) candidates.Add(number);
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var signed)) candidates.Add(unchecked((uint)signed));
        var hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text.Substring(2) : text;
        if (uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number)) candidates.Add(number);
        var matched = new List<uint>();
        foreach (var candidate in candidates) if (expected.Contains(candidate)) matched.Add(candidate);
        if (matched.Count == 1) { value = matched[0]; return true; }
        if (matched.Count > 1) return false;
        // Unrecognized states invalidate the old layout; never retain stale danger cells.
        if (uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return true;
        return uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    [ScriptMethod(name: "关联环境显现/交换/结束范围", eventType: EventTypeEnum.EnvControl, userControl: false)]
    public void ObserveEnvironmentRange(Event ev, ScriptAccessory accessory)
    {
        lock (_gate)
        {
            if (_disposed || _environmentLayouts.Length == 0) return;
            DraftNowMs();
            if (!byte.TryParse(ev["Index"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)) return;
            var scopes = new HashSet<uint>();
            foreach (var layout in _environmentLayouts) scopes.Add(layout.Scope);
            var scopeText = ev["EventId"]; if (scopeText.Length == 0) scopeText = ev["EnvId"];
            uint scope;
            if (scopeText.Length > 0) { if (!TryPreviewNumber(scopeText, scopes, out scope) || !scopes.Contains(scope)) return; }
            else { if (scopes.Count != 1) return; scope = 0; foreach (var id in scopes) scope = id; }
            var expected = new HashSet<uint>();
            foreach (var layout in _environmentLayouts)
                if (layout.Scope == scope) for (var i = 0; i < layout.Indices.Length; i++) if (layout.Indices[i] == index) expected.Add(layout.States[i]);
            if (expected.Count == 0) return;
            if (!_environmentState.TryGetValue(scope, out var state)) _environmentState[scope] = state = new();
            // Some KDY builds expose a local ushort Flag beside the complete
            // packet State. A recognized full state must win over that fragment.
            var parsed = false; uint value = 0;
            foreach (var text in new[] { ev["State"], ev["Flag"] })
                if (TryPreviewNumber(text, expected, out var candidate) && expected.Contains(candidate))
                { value = candidate; parsed = true; break; }
            if (!parsed)
            {
                var text = ev["State"]; if (text.Length == 0) text = ev["Flag"];
                if (!TryPreviewNumber(text, expected, out value) || (ev["State"].Length==0 && value <= ushort.MaxValue)) return;
            }
            state[index] = value;
            foreach (var layout in _environmentLayouts) if (layout.Scope == scope && layout.Indices.Length > 0 && layout.Indices[0] == index
                && state.TryGetValue(index,out var current) && current == layout.States[0])
            {
                state.Clear(); state[index]=current; _previewLinks.Clear();
                foreach (var key in new List<(uint Scope,uint Action)>(_environmentSuppressed)) if (key.Scope==scope) _environmentSuppressed.Remove(key);
                foreach (var key in new List<(uint Scope,uint Action)>(_helperInvalidated)) if (key.Scope==scope) _helperInvalidated.Remove(key);
                break;
            }
            UpdateEnvironmentRangesLocked(accessory);
        }
    }

    private void UpdateEnvironmentRangesLocked(ScriptAccessory accessory)
    {
        var matched = new Dictionary<(uint Scope, uint Action), int>();
        for (var n = 0; n < _environmentLayouts.Length; n++)
        {
            var layout = _environmentLayouts[n];
            if (!DraftSkillAllowed(layout.Action)) continue;
            if (!_environmentState.TryGetValue(layout.Scope, out var state)) continue;
            var valid = true;
            for (var i = 0; i < layout.Indices.Length; i++)
                if (!state.TryGetValue(layout.Indices[i], out var value) || value != layout.States[i]) { valid = false; break; }
            if (!valid) continue;
            foreach (var expectedLink in layout.Helpers)
            {
                var found = false;
                foreach (var link in _previewLinks.Values) if (SamePreviewLink(link, expectedLink)) { found = true; break; }
                if (!found) { valid = false; break; }
            }
            if (!valid) continue;
            // A recognized exchange helper blocks the unexchanged fallback until the
            // complete helper constellation has matched. Packet arrival order cannot flash an old board.
            if (layout.Helpers.Length == 0)
                foreach (var other in _environmentLayouts) if (other.Scope == layout.Scope && other.Action == layout.Action && other.Helpers.Length > 0)
                {
                    var sameState = true;
                    for (var i=0;i<other.Indices.Length;i++) if (!state.TryGetValue(other.Indices[i],out var value) || value != other.States[i]) sameState=false;
                    if (sameState)
                    {
                        if (_helperInvalidated.Contains((layout.Scope,layout.Action))) valid=false;
                        foreach (var expectedLink in other.Helpers)
                            foreach (var link in _previewLinks.Values) if (link.Id == expectedLink.Id) valid = false;
                    }
                }
            if (valid && (!matched.TryGetValue((layout.Scope,layout.Action),out var prior) || _environmentLayouts[prior].Helpers.Length < layout.Helpers.Length))
                matched[(layout.Scope, layout.Action)] = n;
        }
        foreach (var key in new List<(uint Scope, uint Action)>(_environmentSuppressed)) if (!matched.ContainsKey(key)) _environmentSuppressed.Remove(key);
        foreach (var key in new List<(uint Scope, uint Action)>(_environmentDrawn.Keys))
        {
            var old = _environmentLayouts[_environmentDrawn[key]];
            _environmentState.TryGetValue(key.Scope,out var state);
            var transition = !matched.ContainsKey(key) && old.Resolution.Count > 0 && state != null;
            var endingSeen = false;
            if (transition)
                for (var i=0;i<old.Indices.Length;i++)
                {
                    if (state.TryGetValue(old.Indices[i],out var observed) && observed!=old.States[i]) endingSeen=true;
                    if (!state.TryGetValue(old.Indices[i],out var value) ||
                        (value!=old.States[i] && (!old.Resolution.TryGetValue(old.Indices[i],out var ending) || value!=ending))) transition=false;
                }
            transition &= endingSeen;
            if (transition && !_environmentHandoffUntil.ContainsKey(key)) _environmentHandoffUntil[key]=DraftNowMs()+500;
            var handoff=transition && _environmentHandoffUntil.TryGetValue(key,out var until) && DraftNowMs()<until;
            if (!EnableRanges || !EnableAppearanceRanges || _environmentSuppressed.Contains(key) ||
                (!handoff && (!matched.TryGetValue(key,out var n) || n!=_environmentDrawn[key])))
            { accessory.Method.RemoveDraw("^" + Prefix + "Env_" + key.Scope + "_" + key.Action + "_.*"); _environmentDrawn.Remove(key); _environmentHandoffUntil.Remove(key); }
        }
        if (!EnableRanges || !EnableAppearanceRanges) return;
        foreach (var pair in matched)
        {
            var key = pair.Key;
            if (_environmentDrawn.ContainsKey(key) || _environmentSuppressed.Contains(key)) continue;
            var layout = _environmentLayouts[pair.Value];
            for (var i = 0; i < layout.Cells.Length; i++)
            {
                var cell = layout.Cells[i]; var dp = accessory.Data.GetDefaultDrawProperties();
                dp.Name = Prefix + "Env_" + key.Scope + "_" + key.Action + "_" + i;
                dp.Owner = 0; dp.Position = cell.Position; dp.FixRotation = true; dp.Rotation = cell.Rotation;
                dp.Scale = layout.Shape.Scale; dp.InnerScale = new Vector2(layout.Shape.Inner); dp.Radian = layout.Shape.Radian;
                dp.Color = accessory.Data.DefaultDangerColor; dp.Delay = 0; dp.DestoryAt = int.MaxValue;
                accessory.Method.SendDraw(DrawModeEnum.Default, layout.Shape.Type, dp);
            }
            _environmentDrawn[key] = pair.Value;
        }
    }

    private static bool SamePreviewLink(PreviewLink a, PreviewLink b)
    {
        if (a.Id != b.Id) return false;
        static bool Near(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X,a.Z),new Vector2(b.X,b.Z)) <= .75f;
        return (a.SourceData == b.SourceData && a.TargetData == b.TargetData && Near(a.SourcePosition,b.SourcePosition) && Near(a.TargetPosition,b.TargetPosition))
            || (a.SourceData == b.TargetData && a.TargetData == b.SourceData && Near(a.SourcePosition,b.TargetPosition) && Near(a.TargetPosition,b.SourcePosition));
    }

    [ScriptMethod(name: "范围关联交换helper连线", eventType: EventTypeEnum.Tether, userControl: false)]
    public void ObserveRangeHelper(Event ev, ScriptAccessory accessory)
    {
        lock (_gate)
        {
            if (_disposed) return;
            var ids = new HashSet<uint>();
            foreach (var layout in _environmentLayouts) foreach (var link in layout.Helpers) ids.Add(link.Id);
            if (!TryPreviewNumber(ev["Id"],ids,out var id) || !ids.Contains(id)) return;
            if (!TrySnapshotPosition(accessory,ev.SourceId,out var source) || !TrySnapshotPosition(accessory,ev.TargetId,out var target)) return;
            uint sourceData=0,targetData=0;
            foreach (var obj in accessory.Data.Objects) if (obj.Address != 0 && (byte)obj.ObjectKind != 1)
            {
                if (obj.GameObjectId == ev.SourceId || obj.EntityId == ev.SourceId) sourceData=obj.DataId;
                if (obj.GameObjectId == ev.TargetId || obj.EntityId == ev.TargetId) targetData=obj.DataId;
            }
            if (sourceData == 0 || targetData == 0) return;
            _previewLinks[(ev.SourceId,ev.TargetId,id)] = new() { Id=id,SourceData=sourceData,TargetData=targetData,SourcePosition=source,TargetPosition=target };
            UpdateEnvironmentRangesLocked(accessory);
        }
    }

    [ScriptMethod(name: "范围关联helper连线结束", eventType: EventTypeEnum.TetherRemove, userControl: false)]
    public void RemoveRangeHelper(Event ev, ScriptAccessory accessory)
    {
        lock (_gate)
        {
            ClearPreviewLinksLocked(ev.SourceId,ev.TargetId,false);
            UpdateEnvironmentRangesLocked(accessory);
        }
    }

    private void ClearPreviewLinksLocked(ulong source,ulong target,bool eitherEnd)
    {
        foreach (var key in new List<(ulong Source,ulong Target,uint Id)>(_previewLinks.Keys))
            if ((key.Source == source || (eitherEnd && key.Target == source)) && (target == 0 || target == key.Target))
            {
                _previewLinks.Remove(key);
                foreach (var layout in _environmentLayouts) foreach (var link in layout.Helpers)
                    if (link.Id == key.Id) _helperInvalidated.Add((layout.Scope,layout.Action));
            }
    }

    private void UpdateAppearanceRangesLocked(ScriptAccessory accessory)
    {
        if (_appearanceSpecs.Count == 0) return;
        var seen = new HashSet<ulong>();
        foreach (var obj in accessory.Data.Objects)
        {
            if (obj.Address == 0 || (byte)obj.ObjectKind != 2 || !_appearanceSpecs.TryGetValue(obj.DataId, out var spec)) continue;
            var id = obj.GameObjectId; seen.Add(id);
            if (!EnableRanges || !EnableAppearanceRanges || !DraftSkillAllowed(spec.Action) || _appearanceEnded.Contains(id))
            { if (_appearanceDrawn.Remove(id, out var old)) accessory.Method.RemoveDraw("^" + old + "$" ); continue; }
            if (_appearanceDrawn.ContainsKey(id)) continue;
            var dp = accessory.Data.GetDefaultDrawProperties();
            dp.Name = Prefix + "Appearance_" + id.ToString("X"); dp.Owner = id; dp.FixRotation = false;
            dp.Scale = spec.Shape.Scale; dp.InnerScale = new Vector2(spec.Shape.Inner); dp.Radian = spec.Shape.Radian;
            dp.Color = accessory.Data.DefaultDangerColor; dp.Delay = 0; dp.DestoryAt = int.MaxValue;
            accessory.Method.SendDraw(DrawModeEnum.Default, spec.Shape.Type, dp); _appearanceDrawn[id] = dp.Name;
        }
        foreach (var id in new List<ulong>(_appearanceDrawn.Keys)) if (!seen.Contains(id))
        { accessory.Method.RemoveDraw("^" + _appearanceDrawn[id] + "$" ); _appearanceDrawn.Remove(id); }
        foreach (var id in new List<ulong>(_appearanceEnded)) if (!seen.Contains(id)) _appearanceEnded.Remove(id);
    }

    private void HandoffPreviewLocked(uint action, ulong source, ScriptAccessory accessory)
    {
        foreach (var layout in _environmentLayouts) if (layout.Action == action)
        {
            var key = (layout.Scope, layout.Action); _environmentSuppressed.Add(key);
            accessory.Method.RemoveDraw("^" + Prefix + "Env_" + layout.Scope + "_" + action + "_.*"); _environmentDrawn.Remove(key);
        }
        foreach (var obj in accessory.Data.Objects) if (obj.Address != 0 && (obj.GameObjectId == source || obj.EntityId == source))
        {
            var id = obj.GameObjectId;
            if (_appearanceDrawn.Remove(id, out var name)) accessory.Method.RemoveDraw("^" + name + "$" );
            if (_appearanceSpecs.ContainsKey(obj.DataId)) _appearanceEnded.Add(id);
            break;
        }
    }
""");
    }
}
