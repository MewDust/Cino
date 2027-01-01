using System.Numerics;

namespace DrawPre;

public sealed record GroundFireSequence(ActionInfo SeedAction, ActionInfo FollowAction, uint SourceDataId,
    float ForwardStep, float SideStep, int IntervalMs, int FirstEffectDelayMs, int Steps, int Samples)
{
    // Steps is the number of follow-up cells, excluding the seed/origin.
    public int TotalCells => Steps + 1;
}

// Learn a moving chain from one actor at a time. Neither names, encounter IDs,
// world coordinates nor a count borrowed from another encounter identify it.
internal sealed class GroundFireSequenceCapture
{
    private readonly List<TimelineEvent> events = [];
    public bool Truncated { get; private set; }
    public void Reset() { events.Clear(); Truncated = false; }
    public void Observe(TimelineEvent e)
    {
        if (e.Type is not ("StartCasting" or "ActionEffect" or "CastCancel" or "EntityDespawnObserved" or "SegmentStart" or "SessionStop")) return;
        if (events.Count < 16384) events.Add(e); else Truncated = true;
    }
    private static double Time(TimelineEvent e) => e.EncounterMs ?? e.ReplayMs ?? e.ElapsedMs;
    private static bool Position(EntityInfo? actor, out Vector3 position)
    {
        position = actor?.Position?.Vector ?? new(float.NaN);
        return float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }
    private static bool Circle(ActionInfo? a) => a is { Found: true, CastType: 2 or 7, Shape.Radius: > 0 };
    public GroundFireSequence[] Snapshot()
    {
        var found = new List<GroundFireSequence>();
        var traces = new HashSet<(string Source, uint Seed, uint Sequence)>();
        var ends = events.GroupBy(e => e.Segment).ToDictionary(g => g.Key, g => g.Max(Time));
        foreach (var actor in events.Where(e => e.SourceId != null || e.Entity != null)
            .GroupBy(e => (e.Segment, Source: e.SourceId ?? e.Entity!.EntityId)))
        {
            var rows = actor.OrderBy(Time).ToArray();
            for (var index = 0; index < rows.Length; index++)
            {
                var seed = rows[index];
                if (seed.Type != "StartCasting" || !Circle(seed.Action) || seed.CastSeconds is not (> 0 and < 30) ||
                    seed.Source is not { KindRaw: 2, DataId: > 0 } source || seed.SourceId != seed.TargetId ||
                    !float.IsFinite(source.Rotation) || !Position(source, out var origin)) continue;
                var end = Time(seed) + seed.CastSeconds.Value * 1000;
                var tail = rows.Skip(index + 1).TakeWhile(e => e.Type is not ("StartCasting" or "CastCancel" or "EntityDespawnObserved")).ToArray();
                var effects = new List<TimelineEvent>();
                foreach (var hit in tail.Where(e => e.Type == "ActionEffect"))
                {
                    if (effects.Count > 0 && effects[^1] is var previous && hit.Action?.Id == previous.Action?.Id &&
                        ((hit.GlobalSequence is > 0 && hit.GlobalSequence == previous.GlobalSequence) ||
                        (Time(hit) - Time(previous) < 150 && Position(hit.Source, out var hp) && Position(previous.Source, out var pp) && Vector3.Distance(hp, pp) < .25f))) continue;
                    effects.Add(hit);
                }
                if (effects.Count is < 4 or > 33 || effects[0].Action?.Id != seed.Action!.Id ||
                    Time(effects[0]) < end - 50 || Time(effects[0]) > end + 1000 ||
                    !Position(effects[0].Source, out var first) || Vector3.Distance(first, origin) > .5f) continue;
                var follow = effects[1].Action;
                if (!Circle(follow) || effects.Skip(1).Any(e => e.Action?.Id != follow!.Id) ||
                    effects.Any(e => e.Source?.DataId != source.DataId || e.Source.KindRaw != 2 || !Circle(e.Action) ||
                        e.Action!.CastType != seed.Action.CastType || e.Action.Shape.Radius != seed.Action.Shape.Radius ||
                        !float.IsFinite(e.Source.Rotation) || Math.Abs(Math.IEEERemainder(e.Source.Rotation - source.Rotation, Math.PI * 2)) > .03)) continue;
                var intervals = effects.Zip(effects.Skip(1), (a, b) => Time(b) - Time(a)).ToArray();
                var interval = intervals.Average();
                if (intervals.Any(t => t < 300 || t > 5000 || Math.Abs(t - interval) > Math.Max(120, interval * .08))) continue;
                // A cut at the end of the file/seek cannot establish the last step.
                var boundary = rows.Skip(index + 1 + tail.Length).FirstOrDefault();
                if (boundary?.Type == "CastCancel" ||
                    (boundary != null && boundary.Type != "EntityDespawnObserved" && Time(boundary) - Time(effects[^1]) < interval * 1.5) ||
                    (boundary == null && ends[seed.Segment] - Time(effects[^1]) < interval * 1.5)) continue;
                var positions = new List<Vector3>();
                foreach (var hit in effects) if (Position(hit.Source, out var p)) positions.Add(p);
                if (positions.Count != effects.Count) continue;
                var moves = positions.Zip(positions.Skip(1), (a, b) => b - a).ToArray();
                var step = moves.Aggregate(Vector3.Zero, (a, b) => a + b) / moves.Length;
                var distance = new Vector2(step.X, step.Z).Length();
                if (distance is < 1 or > 40 || Math.Abs(step.Y) > .2f || moves.Any(v => Vector3.Distance(v, step) > Math.Max(.2f, distance * .025f))) continue;
                var forward = step.X * MathF.Sin(source.Rotation) + step.Z * MathF.Cos(source.Rotation);
                var side = step.X * MathF.Cos(source.Rotation) - step.Z * MathF.Sin(source.Rotation);
                // A consistent translation must also be announced by the live seed facing.
                if (forward < 1 || Math.Abs(side) > Math.Max(.25f, distance * .03f)) continue;
                if (effects[0].GlobalSequence is uint sequence && sequence > 0 && !traces.Add((seed.SourceId!, seed.Action.Id, sequence))) continue;
                found.Add(new(seed.Action, follow!, source.DataId, forward, side,
                    (int)Math.Round(interval), (int)Math.Round(Math.Max(0, Time(effects[0]) - end)), effects.Count - 1, 1));
            }
        }
        return found.GroupBy(s => (s.SeedAction.Id, s.SourceDataId)).Where(g => g.Count() >= 2 &&
                g.Select(s => (s.FollowAction.Id, s.Steps)).Distinct().Count() == 1 &&
                g.Max(s => s.ForwardStep) - g.Min(s => s.ForwardStep) <= .2f &&
                g.Max(s => s.SideStep) - g.Min(s => s.SideStep) <= .2f &&
                g.Max(s => s.IntervalMs) - g.Min(s => s.IntervalMs) <= 120 &&
                g.Max(s => s.FirstEffectDelayMs) - g.Min(s => s.FirstEffectDelayMs) <= 150)
            .Select(g => g.First() with { ForwardStep = g.Average(s => s.ForwardStep), SideStep = g.Average(s => s.SideStep),
                IntervalMs = (int)Math.Round(g.Average(s => s.IntervalMs)), FirstEffectDelayMs = (int)Math.Round(g.Average(s => s.FirstEffectDelayMs)), Samples = g.Count() }).ToArray();
    }
}
