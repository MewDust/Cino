using DrawPre;

// Synthetic observations only: no replay, installed scripts or encounter logs.
internal static class TimingChecks
{
    public static void Run()
    {
        var checks = 0;
        void Check(bool ok, string message) { checks++; if (!ok) throw new Exception(message); }
        foreach (var unitsPerSecond in new[] { 1d, 1000d })
        {
            var clock = new ReplayTimebase();
            ReplayTimebase.Reading r = default;
            for (var i = 0; i <= 20; i++) r = clock.Read(i * 100, true, (10 + i * .1) * unitsPerSecond, false, 1, 1);
            Check(r.Scale == 1000 / unitsPerSecond, "Both second and millisecond readings must calibrate.");
            Check(Math.Abs(r.TimeMs - 2000) < 1 && Math.Abs(r.ReplayMs!.Value - 12000) < 1,
                "Calibration must preserve the logical deadline and absolute replay position.");
            var before = r.TimeMs;
            r = clock.Read(2100, true, 12 * unitsPerSecond, true, 1, 1);
            r = clock.Read(5100, true, 12 * unitsPerSecond, true, 1, 1);
            Check(Math.Abs(r.TimeMs - before) < 1, "Paused playback must not consume a cast.");
            r = clock.Read(5200, true, 12 * unitsPerSecond, false, 2, 1);
            r = clock.Read(6200, true, 14 * unitsPerSecond, false, 2, 1);
            Check(Math.Abs(r.TimeMs - before - 2000) < 1, "Two-times playback must consume two seconds of a cast per wall second.");
            r = clock.Read(6200, true, 14 * unitsPerSecond, false, .5f, 1);
            r = clock.Read(7200, true, 14.5 * unitsPerSecond, false, .5f, 1);
            Check(Math.Abs(r.TimeMs - before - 2500) < 1, "Half-speed playback must consume only half a second per wall second.");
            var epoch = r.Epoch;
            r = clock.Read(7300, true, 11 * unitsPerSecond, false, .5f, 1);
            Check(r.Epoch > epoch, "Backward seek must invalidate the old drawing generation.");
            epoch = r.Epoch;
            r = clock.Read(7400, true, 25 * unitsPerSecond, false, .5f, 1);
            Check(r.Epoch > epoch, "Forward seek must invalidate queued future waves too.");
            epoch = r.Epoch;
            r = clock.Read(7500, true, 0, false, 1, 2);
            Check(r.Epoch > epoch && r.Scale == null, "A different recording must recalibrate its clock.");
        }
        var stopped = new ReplayTimebase();
        for (var i = 0; i < 100; i++) stopped.Read(i * 20, true, 0, true, 1, 1);
        Check(stopped.Read(2000, true, 0, true, 1, 1).Scale == null, "A stopped clock cannot establish units.");

        var action = new ActionInfo { Id=900001, ActionType=1, Found=true, NameZh="合成范围", CastType=2,
            Shape=Geometry.Interpret(2,6,0) };
        var source = new EntityInfo { EntityId="40000001", DataId=900010, KindRaw=2, Position=new(100,0,100) };
        TimelineEvent Event(string type,double now,float? cast=null) => new() { Type=type, Segment=1, EncounterMs=now,
            SourceId=source.EntityId, TargetId=source.EntityId, Source=source, Target=source,
            EffectPosition=new(120,0,100), Action=action, CastSeconds=cast };
        var capture = new KdyDraftCapture(); capture.Reset("合成输入",1);
        capture.Observe(Event("StartCasting",0,2));
        capture.Observe(Event("StartCasting",1000,4));
        capture.Observe(Event("ActionEffect",2300)); // Previous use resolves after the new cast has started.
        capture.Observe(Event("CastCancel",3000));
        var skill = capture.Snapshot(true).Skills.Single();
        Check(skill.Anchors.SequenceEqual(["EffectPosition"]), "An explicit ground position must outrank self-target identity.");
        Check(skill.Windows.Length==2 && skill.Windows.All(w=>w.Cancelled) && skill.Windows[1].EndMs==3000,
            "Replacement and cancellation must close the correct source's cast windows.");
        Check(skill.EffectExtraMs.Length==0 && skill.Windows.All(w=>w.EffectAtMs==null),
            "An old effect must not consume or confirm a newer cast.");
        Check(KdyDraftGenerator.Plan(skill).FallbackDurationMs==0,
            "Variable cast durations must not borrow the median duration of another occurrence.");
        var text = KdyDraftGenerator.Generate(capture.Snapshot(true),new()).Source;
        Check(!text.Contains("ScriptCache") && !text.Contains("Microsoft.CodeAnalysis"),
            "Generated scripts must stand alone without the reference directory or parser libraries.");
        Check(text.Contains("private sealed class ReplayTimebase") && text.Contains("SourceDataId:900010"),
            "Generated scripts must include their clock and the observed source restriction.");
        DraftSkill WaveSkill(uint id, string actor, double end, int samples, bool cancelled=false) => new()
        {
            Action=action with { Id=id }, Casts=samples, Effects=samples, CastSeconds=[(float)(end/1000)],
            Shapes=[action.Shape], Anchors=["Source"], SourceDataIds=[900010], Territories=[1],
            Windows=Enumerable.Range(0,samples).Select(i=>new DraftCastWindow(1,i*10000,i*10000+end)
                { SourceId=actor,SourceDataId=900010,EffectAtMs=i*10000+end+250,Cancelled=cancelled }).ToArray(),
        };
        string Waves(DraftSkill a,DraftSkill b) => KdyDraftGenerator.Generate(
            new("合成波次",[1],[a,b],[],[],[],true,[]),new()).Source;
        const string linked="QueueAoeLocked(ev.SourceId, Action_900102, \"Wave_900101\"";
        Check(!Waves(WaveSkill(900101,"40000001",2000,1),WaveSkill(900102,"40000002",4000,1)).Contains(linked),
            "One coincidental overlapping cast must not establish a cross-ID wave group.");
        Check(Waves(WaveSkill(900101,"40000001",2000,2),WaveSkill(900102,"40000002",4000,2)).Contains(linked),
            "Repeated confirmed overlapping casts from different same-type actors may establish a wave candidate.");
        Check(!Waves(WaveSkill(900101,"40000001",2000,2),WaveSkill(900102,"40000001",4000,2)).Contains(linked),
            "Replacement casts from one actor must never establish simultaneous waves.");
        Check(!Waves(WaveSkill(900101,"40000001",2000,2),WaveSkill(900102,"40000002",4000,2,true)).Contains(linked),
            "Cancelled casts must not establish a wave group.");
        Console.WriteLine($"{checks} synthetic clock/cast checks passed; no encounter recording was read.");
    }
}
