using System.Text;

namespace DrawPre;

public static partial class KdyDraftGenerator
{
    private static IEnumerable<(GroundFireSequence Sequence, DraftPlan Plan)> GroundFirePlans(DraftSession session, DraftOptions options)
    {
        foreach (var sequence in session.GroundFireSequences)
        {
            var seed = session.Skills.FirstOrDefault(s => s.Action.Id == sequence.SeedAction.Id);
            var follow = session.Skills.FirstOrDefault(s => s.Action.Id == sequence.FollowAction.Id);
            if (seed == null || follow == null || !KdyDraftCapture.Matches(seed.Action, options.SkillFilter) ||
                !KdyDraftCapture.Matches(follow.Action, options.SkillFilter) ||
                options.SkillRules.Any(r => r.Enabled && (r.ActionId == seed.Action.Id || r.ActionId == follow.Action.Id))) continue;
            var plan = Plan(seed, options);
            var next = Plan(follow with { Casts = 1, Anchors = ["Source"] }, options);
            if (!plan.HasDrawing || !next.HasDrawing || plan.DrawType != "Circle" || next.DrawType != "Circle" ||
                plan.Radius != next.Radius || plan.Anchor != "Source" || !plan.SourceDataIds.Contains(sequence.SourceDataId)) continue;
            yield return (sequence, plan);
        }
    }

    private static void AppendGroundFireFields(StringBuilder b, DraftSession session, DraftOptions options)
    {
        b.AppendLine("    [UserSetting(\"提前显示已确认的步进地火路径，实际判定逐格销毁\")] public bool EnableGroundFireSequences { get; set; } = true;");
        b.AppendLine("    private sealed class GroundFireSpec { public uint Seed, Follow, Data; public int Duration, Interval, FirstLag, Count; public float Radius, Forward, Side; }");
        b.AppendLine("    private sealed class GroundFireRun { public GroundFireSpec Spec; public Vector3 Origin, Step; public double CastEnd; public string[] Names; public double[] Due; public bool[] Resolved; public readonly HashSet<string> Seen = new(); }");
        b.AppendLine("    private readonly Dictionary<ulong,GroundFireRun> _groundFireRuns = new();");
        b.AppendLine("    private readonly GroundFireSpec[] _groundFireSpecs = new GroundFireSpec[] {");
        foreach (var (s, p) in GroundFirePlans(session, options))
        {
            b.AppendLine($"        // 数字技能ID {s.SeedAction.Id}（文字技能ID：{Comment(Name(s.SeedAction))}）→ {s.FollowAction.Id}（文字技能ID：{Comment(Name(s.FollowAction))}）。");
            b.AppendLine($"        // {s.Samples}条同实例路径：后续{s.Steps}格，前进{Number(s.ForwardStep)}米/格，间隔{s.IntervalMs}ms；从当次起点/面向生成，不写死录像坐标。普通分波设置不隐藏这些已确认的后续格。");
            b.AppendLine($"        new() {{ Seed={s.SeedAction.Id}u, Follow={s.FollowAction.Id}u, Data={s.SourceDataId}u, Duration={p.FallbackDurationMs}, Interval={s.IntervalMs}, FirstLag={s.FirstEffectDelayMs}, Count={s.Steps}, Radius={Float(p.Radius!.Value)}, Forward={Float(s.ForwardStep)}, Side={Float(s.SideStep)} }},");
        }
        b.AppendLine("    };");
    }

    private static void AppendGroundFireMethods(StringBuilder b) => b.AppendLine("""

    private void ClearGroundFireLocked(ulong source, ScriptAccessory accessory)
    {
        if (!_groundFireRuns.Remove(source, out var run)) return;
        foreach (var name in run.Names) accessory.Method.RemoveDraw("^" + name + "$");
    }

    private static bool TryGroundFirePosition(Event ev, ScriptAccessory accessory, out Vector3 position)
    {
        if (ev["SourcePosition"].Length > 0)
        {
            position = ev.SourcePosition;
            if (float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z) &&
                (position.LengthSquared() >= .01f || (TrySnapshotPosition(accessory, ev.SourceId, out var p) && Vector3.Distance(position, p) < .25f))) return true;
        }
        return TrySnapshotPosition(accessory, ev.SourceId, out position);
    }

    // Called by the normal seed cast entry: own all cells in one place, avoiding
    // a duplicate starting circle or a cast-end cleanup of the whole route.
    private bool StartGroundFireLocked(Event ev, ScriptAccessory accessory, double now)
    {
        if (!EnableGroundFireSequences) return false;
        GroundFireSpec spec = null;
        foreach (var candidate in _groundFireSpecs)
            if (candidate.Seed == ev.ActionId && SourceTypeKey(ev, accessory) == candidate.Data.ToString(CultureInfo.InvariantCulture)) { spec = candidate; break; }
        if (spec == null) return false;
        ClearGroundFireLocked(ev.SourceId, accessory);
        foreach (var key in new List<(ulong Source, uint Action)>(_active.Keys))
            if (key.Source == ev.SourceId) ClearSkillLocked(key.Source, key.Action, accessory);
        var duration = ReadDurationMs(ev, spec.Duration);
        if (!EnableRanges || duration <= 0 || !float.IsFinite(ev.SourceRotation) || !TryGroundFirePosition(ev, accessory, out var origin)) return true;
        var sin = MathF.Sin(ev.SourceRotation); var cos = MathF.Cos(ev.SourceRotation);
        var step = new Vector3(sin * spec.Forward + cos * spec.Side, 0, cos * spec.Forward - sin * spec.Side);
        var run = new GroundFireRun { Spec = spec, Origin = origin, Step = step, CastEnd = now + duration,
            Names = new string[spec.Count + 1], Due = new double[spec.Count + 1], Resolved = new bool[spec.Count + 1] };
        var prefix = Prefix + "GroundFire_" + ev.SourceId.ToString("X") + "_" + (++_serial) + "_";
        for (var i = 0; i < run.Names.Length; i++)
        {
            run.Names[i] = prefix + i;
            run.Due[i] = run.CastEnd + spec.FirstLag + i * spec.Interval;
            var dp = accessory.Data.GetDefaultDrawProperties();
            dp.Name = run.Names[i]; dp.Owner = 0; dp.Position = origin + step * i;
            dp.Scale = new Vector2(spec.Radius); dp.Color = accessory.Data.DefaultDangerColor;
            dp.Delay = 0; dp.DestoryAt = int.MaxValue; // 由实际判定/机制时钟逐格清理，暂停不消耗寿命。
            accessory.Method.SendDraw(DrawModeEnum.Default, DrawTypeEnum.Circle, dp);
        }
        _groundFireRuns[ev.SourceId] = run;
        return true;
    }

    [ScriptMethod(name: "步进地火按来源和落点逐格结算", eventType: EventTypeEnum.ActionEffect, userControl: false)]
    public void AdvanceGroundFire(Event ev, ScriptAccessory accessory)
    {
        lock (_gate)
        {
            if (_disposed || !_groundFireRuns.ContainsKey(ev.SourceId)) return;
            var now = DraftNowMs();
            if (!_groundFireRuns.TryGetValue(ev.SourceId, out var run)) return;
            var spec = run.Spec;
            if (ev.ActionId != spec.Seed && ev.ActionId != spec.Follow) return;
            if (now < run.CastEnd - 50) return; // 旧一轮的延迟包不能消费本次预览。
            var sequence = ev["Sequence"];
            if (ulong.TryParse(sequence, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sequenceNumber) && sequenceNumber == 0) sequence = "";
            if (sequence.Length > 0 && run.Seen.Contains(sequence)) return;
            if (!TryGroundFirePosition(ev, accessory, out var position)) { ClearGroundFireLocked(ev.SourceId, accessory); return; }
            var projected = Vector3.Dot(position - run.Origin, run.Step) / run.Step.LengthSquared();
            if (!float.IsFinite(projected) || projected < -.25f || projected > spec.Count + .25f) { ClearGroundFireLocked(ev.SourceId, accessory); return; }
            var index = (int)MathF.Round(projected);
            if (Vector3.Distance(position, run.Origin + run.Step * index) > Math.Max(.5f, run.Step.Length() * .05f) ||
                (spec.Seed != spec.Follow && (ev.ActionId == spec.Seed ? index != 0 : index == 0))) { ClearGroundFireLocked(ev.SourceId, accessory); return; }
            if (run.Resolved[index]) return; // 多目标效果包、重复包、迟到包只消费同一格。
            var grace = Math.Max(750, spec.Interval * .75);
            if (now < run.Due[index] - grace) return;
            if (now > run.Due[index] + grace) { ClearGroundFireLocked(ev.SourceId, accessory); return; }
            if (sequence.Length > 0) run.Seen.Add(sequence);
            run.Resolved[index] = true;
            accessory.Method.RemoveDraw("^" + run.Names[index] + "$");
            // Actual hits re-anchor the remaining deadlines, without moving or
            // re-sending future cells. Packet jitter cannot accumulate each step.
            for (var i = index + 1; i < run.Due.Length; i++) if (!run.Resolved[i]) run.Due[i] = now + (i - index) * spec.Interval;
            var complete = true; foreach (var resolved in run.Resolved) if (!resolved) complete = false;
            if (complete) _groundFireRuns.Remove(ev.SourceId);
        }
    }

    private void UpdateGroundFireRangesLocked(double now, ScriptAccessory accessory)
    {
        foreach (var source in new List<ulong>(_groundFireRuns.Keys))
        {
            var run = _groundFireRuns[source];
            if (!EnableRanges || !EnableGroundFireSequences || !TrySnapshotPosition(accessory, source, out _)) { ClearGroundFireLocked(source, accessory); continue; }
            var complete = true;
            for (var i = 0; i < run.Due.Length; i++)
            {
                if (run.Resolved[i]) continue;
                // Missing resolution packets expire only the matching cell.
                if (now > run.Due[i] + Math.Max(750, run.Spec.Interval * .75))
                { run.Resolved[i] = true; accessory.Method.RemoveDraw("^" + run.Names[i] + "$"); }
                else complete = false;
            }
            if (complete) _groundFireRuns.Remove(source);
        }
    }
""");
}
