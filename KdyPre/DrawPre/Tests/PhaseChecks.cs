using DrawPre;

internal static class PhaseChecks
{
    private static TimelineEvent Context(byte weather, uint map = 100, uint territory = 1, int segment = 1) =>
        new() { Type = "MapWeatherContext", Segment = segment, MapId = map, WeatherId = weather, TerritoryId = territory };
    private static TimelineEvent Action(uint id, int segment = 1) => new() { Type = "StartCasting", Segment = segment, TerritoryId = 1,
        SourceId = "40000001", TargetId = "40000001", CastSeconds = 3, Source = new() { EntityId = "40000001", KindRaw = 2, DataId = 900901, Position = new(100, 0, 100) },
        Action = new() { Id = id, Found = true, ActionType = 1, CastType = 2, EffectRangeRaw = 7, Shape = Geometry.Interpret(2, 7, 0) } };
    private static DraftPhase[] Learn(params TimelineEvent[] events)
    { var capture = new DraftPhaseCapture(); foreach (var e in events) capture.Observe(e); return capture.Snapshot(); }
    public static DraftSession Fixture()
    {
        var session = GroundFireChecks.Fixture();
        return session with { Skills = [.. session.Skills, session.Skills[^1] with { Action = session.Skills[^1].Action with { Id = 900804, NameZh = "合成P2专属" } }],
            HasWeatherContext = true, Phases = [new(1, [new(1, 100, 10)], [], [900801, 900802, 900803]),
                new(2, [new(1, 100, 20)], [new(1, 100, 10, 20)], [900803, 900804])] };
    }
    public static void Run()
    {
        var checks = 0;
        void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
        var phases = Learn(Context(10), Action(900801), Context(20), Action(900802));
        Check(phases.Length == 2 && phases[0].ActionIds.SequenceEqual([900801u]) && phases[1].ActionIds.SequenceEqual([900802u]), "A same-map weather change must start the next P and scope its skills.");
        Check(phases[1].EnteringTransitions is [{ MapId: 100, FromWeatherId: 10, ToWeatherId: 20 }], "The exact map and weather transition must be retained.");
        Check(Learn(Context(10), Context(10), Context(10)).Length == 0, "Unchanged weather throughout the recording must generate no phases.");
        Check(Learn(Context(10), Context(20, 200)).Length == 0, "Simultaneous map/weather changes must establish a new baseline without a next P.");
        Check(Learn(Context(10), Context(20, territory: 2)).Length == 0, "A territory change must not count as a same-map phase.");
        Check(Learn(Context(10), Context(0), Context(10)).Length == 0, "Unknown loading weather cannot create a phase.");
        Check(Learn(Context(10), Context(20), Context(10)).Length == 3, "Returning to earlier weather is another transition, not a phase rewind.");
        Check(Learn(Action(900801)).Length == 0, "Legacy recordings without weather/map evidence must remain unscoped.");
        phases = Learn(Context(10), Action(900801), Context(20), Action(900802), Context(20, segment: 2), Action(900803, 2));
        Check(phases.Length == 2 && phases[1].ActionIds.SequenceEqual([900802u, 900803u]), "A seek segment must align only to the unique known weather context.");
        phases = Learn(Context(10), Action(900801), Context(20), Context(10), Context(10, segment: 2), Action(900801, 2));
        Check(phases.Length == 3 && phases.All(p => !p.ActionIds.Contains(900801u)), "Ambiguous repeated-weather seek observations cannot force a skill into one P.");
        phases = Learn(Context(10), Action(900801), Context(20), Action(900801));
        Check(phases.All(p => p.ActionIds.Contains(900801u)), "A shared action must retain membership in every observed P.");
        phases = Learn(Context(10), Action(900801) with { SourceIsPlayer = true }, Context(20));
        Check(phases.All(p=>p.ActionIds.Length == 0), "Player-side actions cannot enter generated phase membership.");
        var capture = new KdyDraftCapture(); capture.Reset("合成分P", 1);
        foreach (var e in new[] { Context(10), Action(900801), Context(20), Action(900802) }) capture.Observe(e);
        Check(capture.Snapshot().Phases.Length == 2, "Production draft capture must preserve phase boundaries.");
        var code = KdyDraftGenerator.Generate(Fixture(), new()).Source;
        Check(code.Contains("#region P1 技能") && code.Contains("#region P2 技能") && code.Contains("#region P1 / P2 共用技能"), "Generated methods must be organized by P, including shared actions.");
        Check(code.Split("public void Cast_900803(").Length == 2, "Shared skill methods must not be duplicated across P regions.");
        Check(code.Contains("天气10 → 20") && code.Contains("[900804u] = new int[] { 2 }"), "Generated phase conditions and per-ID gates must be explicit.");
        Check(KdyDraftGenerator.Generate(GroundFireChecks.Fixture(), new()).Source.Contains("旧技能归属待确认"), "Legacy logs must explain the missing phase evidence.");
        code = KdyDraftGenerator.Generate(GroundFireChecks.Fixture() with { HasWeatherContext = true }, new()).Source;
        Check(code.Contains("HasRecordedPhases = false") && code.Contains("#region 技能绘制（未分P）") && !code.Contains("#region P1"), "A weather-stable recording must have no invented P1 section or phase gate.");
        phases = Learn(Context(10) with {EncounterMs=1000},Action(900801) with {EncounterMs=1100},Context(20) with {EncounterMs=2000},
            Action(900802) with {EncounterMs=2100}, Action(900803) with {EncounterMs=1500,MapId=100,WeatherId=10});
        Check(phases.Length==2, "Late observations carrying the previous weather must not create an extra P.");
        Check(phases[0].ActionIds.Contains(900803u)&&!phases[1].ActionIds.Contains(900803u), "A late action must retain its original phase rather than the arrival-time phase.");
        Console.WriteLine($"{checks} synthetic weather/phase generation checks passed.");
    }
}
