using DrawPre;
using System.Numerics;

internal static class GroundFireChecks
{
    private static readonly ActionInfo Seed = new() { Id = 900801, NameZh = "合成步进起手", Found = true, ActionType = 1,
        CastType = 2, EffectRangeRaw = 7, XAxisModifierRaw = 0, Shape = Geometry.Interpret(2, 7, 0) };
    private static readonly ActionInfo Follow = Seed with { Id = 900802, NameZh = "合成步进后续" };
    private static List<TimelineEvent> Samples(int followSteps = 7)
    {
        var rows = new List<TimelineEvent>();
        for (var actor = 0; actor < 2; actor++)
        {
            var rotation = actor * MathF.PI / 2;
            var origin = new Vector3(100 + actor * 20, 0, 100);
            EntityInfo Source(int step) => new() { EntityId = $"40000{actor + 1:X3}", KindRaw = 2, DataId = 900901,
                Position = Point.From(origin + new Vector3(MathF.Sin(rotation), 0, MathF.Cos(rotation)) * (step * 7)), Rotation = rotation };
            rows.Add(new() { Type = "StartCasting", Segment = 1, TerritoryId = 1, EncounterMs = 1000, CastSeconds = 3,
                Action = Seed, Source = Source(0), SourceId = Source(0).EntityId, TargetId = Source(0).EntityId });
            for (var step = 0; step <= followSteps; step++) rows.Add(new() { Type = "ActionEffect", Segment = 1, TerritoryId = 1,
                EncounterMs = 4300 + step * 1250, GlobalSequence = (uint)(1 + actor * 100 + step), Action = step == 0 ? Seed : Follow,
                Source = Source(step), SourceId = Source(step).EntityId, TargetId = Source(step).EntityId });
        }
        rows.Add(new() { Type = "SessionStop", Segment = 1, EncounterMs = Math.Max(20000,4300 + followSteps * 1250 + 5000) });
        return rows.OrderBy(e => e.EncounterMs).ToList();
    }

    public static DraftSession Fixture()
    {
        var capture = new KdyDraftCapture(); capture.Reset("合成步进地火", 1);
        foreach (var e in Samples()) capture.Observe(e);
        var skill = new DraftSkill { Action = Seed with { Id = 900803, NameZh = "合成普通分波" }, Casts = 2,
            CastSeconds = [3, 5], Shapes = [Seed.Shape], Anchors = ["Source"], SourceDataIds = [900903], Territories = [1] };
        var session = capture.Snapshot(); return session with { Skills = [.. session.Skills, skill] };
    }

    public static void Run()
    {
        var checks = 0;
        void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
        GroundFireSequence[] Learn(IEnumerable<TimelineEvent> samples)
        { var learner = new GroundFireSequenceCapture(); foreach (var e in samples.OrderBy(e => e.EncounterMs)) learner.Observe(e); return learner.Snapshot(); }
        var learned = Learn(Samples());
        Check(learned is [{ Steps: 7, Samples: 2, IntervalMs: 1250, FirstEffectDelayMs: 300 }], "Repeated stable moving chains must preserve the measured step count and cadence.");
        Check(Math.Abs(learned[0].ForwardStep - 7) < .001 && Math.Abs(learned[0].SideStep) < .001, "Different world directions must learn one seed-relative translation.");
        var samples = Samples(); samples.Add(samples.First(e => e.Type == "ActionEffect"));
        Check(Learn(samples).Length == 1, "Duplicate effect packets must not add a ground-fire step.");
        samples = Samples(); samples.RemoveAll(e => e.SourceId == "40000002");
        Check(Learn(samples).Length == 0, "One chain cannot establish a reusable route by itself.");
        samples = Samples(); samples[4] = samples[4] with { Source = samples[4].Source! with { Position = new(180, 0, 180) } };
        Check(Learn(samples).Length == 0, "An irregular translation cannot be extrapolated.");
        samples = Samples(); var index = samples.FindIndex(e => e.SourceId == "40000001" && e.Action?.Id == Follow.Id);
        samples[index] = samples[index] with { EncounterMs = samples[index].EncounterMs + 400 };
        Check(Learn(samples).Length == 0, "Irregular timing cannot establish a stable chain.");
        samples = Samples(); index = samples.FindLastIndex(e => e.SourceId == "40000001" && e.Type == "ActionEffect"); samples.RemoveAt(index);
        Check(Learn(samples).Length == 0, "Conflicting completed chain lengths must remain unpredicted.");
        samples = Samples(); samples.Add(new() { Type = "CastCancel", Segment = 1, EncounterMs = 2000, SourceId = "40000001" });
        Check(Learn(samples).Length == 0, "A cancelled seed cannot contribute evidence.");
        samples = Samples(); index = samples.FindIndex(e => e.SourceId == "40000001" && e.Action?.Id == Follow.Id);
        samples[index] = samples[index] with { Action = Follow with { Shape = Geometry.Interpret(2, 9, 0) } };
        Check(Learn(samples).Length == 0, "Conflicting follow-up geometry cannot borrow the starting radius.");
        samples = Samples().Where(e => e.EncounterMs < 10000).ToList();
        Check(Learn(samples).Length == 0, "An incomplete tail or seek cannot establish the final step.");
        samples = Samples().Select(e => e.Source is {} s ? e with { Source = s with { Rotation = float.NaN } } : e).ToList();
        Check(Learn(samples).Length == 0, "Invalid facing cannot establish a path.");
        samples = Samples().Select(e => e.Source is {} s ? e with { Source = s with { Position = new(100, 0, 100) } } : e).ToList();
        Check(Learn(samples).Length == 0, "Stationary circles must not become moving ground fire.");
        var fixture = Fixture(); Check(fixture.GroundFireSequences.Length == 1, "Production capture must retain sequence evidence.");
        var generated = KdyDraftGenerator.Generate(fixture, new());
        Check(generated.Source.Contains("Seed=900801u, Follow=900802u") && generated.Source.Contains("StartGroundFireLocked(ev, accessory, now)"), "The generated seed must use one path lifecycle.");
        Check(generated.Source.Contains("文字技能ID：合成步进后续") && generated.Source.Contains("数字技能ID 900801"), "Generated paths must identify both numeric and Chinese skill IDs.");
        Check(!KdyDraftGenerator.Generate(fixture, new() { SkillFilter = "900801" }).Source.Contains("Seed=900801u, Follow=900802u"), "Skill filtering must not silently add excluded follow-up IDs.");
        Check(!KdyDraftGenerator.Generate(fixture, new() { SkillRules = [new() { ActionId = 900802, Enabled = true, Shape = "Circle", Radius = 9, Evidence = "合成修订" }] }).Source.Contains("Seed=900801u, Follow=900802u"), "Explicit geometry corrections must disable conflicting automatic routes.");
        var capture = new KdyDraftCapture(); capture.Reset("玩家过滤", 1);
        foreach (var e in Samples()) capture.Observe(e with { SourceIsPlayer = true });
        Check(capture.Snapshot().GroundFireSequences.Length == 0, "Player-side actions must not enter ground-fire inference.");
        samples = Samples().Select(e=>e.Action?.Id==Follow.Id ? e with {Action=Seed}:e).ToList();
        Check(Learn(samples) is [{FollowAction.Id:900801,Steps:7}], "A repeated same-ID moving chain must use the same generic path logic.");
        samples = Samples(); samples.AddRange(Samples().Select(e=>e with {Segment=2,EncounterMs=e.EncounterMs+30000}));
        Check(Learn(samples) is [{Samples:2}], "Replaying the same global effect sequences must not inflate independent chain evidence.");
        foreach(var following in new[] {3,5,6,8,10,20})
            Check(Learn(Samples(following)) is [var route] && route.Steps==following && route.TotalCells==following+1,
                "Ground-fire counts must come from each measured route, never a universal seven-cell constant.");
        Console.WriteLine($"{checks} synthetic ground-fire learning/generation checks passed.");
    }
}
