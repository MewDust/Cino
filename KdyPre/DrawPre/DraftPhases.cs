namespace DrawPre;

public sealed record PhaseWeatherState(uint TerritoryId, uint MapId, byte WeatherId);
public sealed record PhaseWeatherTransition(uint TerritoryId, uint MapId, byte FromWeatherId, byte ToWeatherId);
public sealed record DraftPhase(int Number, PhaseWeatherState[] Contexts, PhaseWeatherTransition[] EnteringTransitions, uint[] ActionIds);

// Segments are separate observations: a seek is never a weather transition.
// Align a partial/seek observation only when its recorded contexts have one
// unambiguous position in the longest observed phase progression.
internal sealed class DraftPhaseCapture
{
    private sealed class Stage
    {
        public double StartMs;
        public HashSet<PhaseWeatherState> Contexts = [];
        public HashSet<PhaseWeatherTransition> Entering = [];
        public HashSet<uint> Actions = [];
    }
    private readonly List<List<Stage>> runs = [];
    private List<Stage>? current;
    private PhaseWeatherState? previous;
    private int segment = int.MinValue;
    private int stageCount;
    private double lastContextMs = double.NegativeInfinity;
    public bool Truncated { get; private set; }
    public bool HasWeatherContext => runs.Count > 0;
    public void Reset() { runs.Clear(); current = null; previous = null; segment = int.MinValue; stageCount = 0; lastContextMs = double.NegativeInfinity; Truncated = false; }
    public void Observe(TimelineEvent e)
    {
        if (e.Segment != segment || e.Type == "SegmentStart") { current = null; previous = null; segment = e.Segment; lastContextMs = double.NegativeInfinity; }
        var at = e.EncounterMs ?? e.ReplayMs ?? e.ElapsedMs;
        var map = e.MapId ?? e.Playback?.MapId;
        var weather = e.WeatherId ?? e.Playback?.WeatherId;
        var replay = e.Playback?.InReplay;
        if (replay == false) return;
        if (e.TerritoryId > 0 && map is > 0 && weather is > 0 && at >= lastContextMs)
        {
            var context = new PhaseWeatherState(e.TerritoryId, map.Value, weather.Value);
            if (current == null)
            {
                if (stageCount >= 512) { Truncated = true; return; }
                current = [new() { StartMs = at }]; runs.Add(current); stageCount++;
            }
            else if (previous is {} old && old.TerritoryId == context.TerritoryId && old.MapId == context.MapId && old.WeatherId != context.WeatherId)
            {
                if (stageCount >= 512) { Truncated = true; return; }
                var next = new Stage { StartMs = at }; next.Entering.Add(new(context.TerritoryId, context.MapId, old.WeatherId, context.WeatherId));
                current.Add(next); stageCount++;
            }
            previous = context; current[^1].Contexts.Add(context);
            lastContextMs = at;
        }
        if (current != null && e.Type is "StartCasting" or "ActionEffect" && e.Action is { IsPlayerAction: false, IsAutoAttack: false } action && !e.SourceIsPlayer)
            current.LastOrDefault(s=>s.StartMs<=at)?.Actions.Add(action.Id); // 迟到事件按原时刻归属，不能制造天气回跳。
    }
    public DraftPhase[] Snapshot()
    {
        if (runs.Count == 0) return [];
        var canonical = runs.OrderByDescending(r => r.Count).First();
        if (canonical.Count < 2) return []; // 整段没有同地图天气变化，即不分P。
        var ambiguous = new HashSet<uint>();
        var result = canonical.Select((s, i) => new Stage { Contexts = [.. s.Contexts], Entering = [.. s.Entering], Actions = [.. s.Actions] }).ToArray();
        foreach (var run in runs.Where(r => !ReferenceEquals(r, canonical)))
        {
            var offsets = Enumerable.Range(0, Math.Max(0, canonical.Count - run.Count + 1)).Where(offset =>
                run.Select((stage, i) => stage.Contexts.IsSubsetOf(canonical[offset + i].Contexts) &&
                    (i == 0 || stage.Entering.SetEquals(canonical[offset + i].Entering))).All(ok => ok)).ToArray();
            if (offsets.Length != 1) { foreach (var stage in run) ambiguous.UnionWith(stage.Actions); continue; }
            for (var i = 0; i < run.Count; i++) result[offsets[0] + i].Actions.UnionWith(run[i].Actions);
        }
        return result.Select((s, i) => new DraftPhase(i + 1, s.Contexts.OrderBy(c => c.TerritoryId).ThenBy(c => c.MapId).ThenBy(c => c.WeatherId).ToArray(),
            s.Entering.OrderBy(c => c.TerritoryId).ThenBy(c => c.MapId).ThenBy(c => c.FromWeatherId).ThenBy(c => c.ToWeatherId).ToArray(), s.Actions.Except(ambiguous).Order().ToArray())).ToArray();
    }
}
