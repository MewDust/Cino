using System.Numerics;

namespace DrawPre;

public sealed record EnvironmentRangeCondition(byte Index, uint State);
public sealed record EnvironmentRangeCell(Point Position, float Rotation);
public sealed record RangeHelperLink(uint Id, uint SourceDataId, uint TargetDataId, Point SourcePosition, Point TargetPosition);
public sealed record EnvironmentRangeLayout(uint TerritoryId, uint EventId, ActionInfo Action, uint SourceDataId,
    EnvironmentRangeCondition[] Conditions, EnvironmentRangeCell[] Cells, int Samples, double LeadMs)
{
    public RangeHelperLink[] Helpers { get; init; } = [];
    public EnvironmentRangeCondition[] ResolutionConditions { get; init; } = [];
}
public sealed record AppearanceRange(uint TerritoryId, uint DataId, ActionInfo Action, int Samples, double MinLeadMs, double MaxLeadMs);

// Learns only from this recording. No encounter IDs, arena coordinates or source scripts.
internal sealed class RangeAssociationCapture
{
    private readonly List<TimelineEvent> signals = [], casts = [];
    public bool Truncated { get; private set; }
    public void Reset() { signals.Clear(); casts.Clear(); Truncated=false; }
    public void Signal(TimelineEvent e)
    {
        if (e.Type is not ("EnvControl" or "NpcSpawnPacket" or "EntitySpawnObserved" or "EObjSpawnPacket" or "EObjSpawnObserved" or "EntityUpdate" or "Tether" or "TetherRemove")) return;
        if (signals.Count < 16384) signals.Add(e); else Truncated=true;
    }
    public void Cast(TimelineEvent e)
    {
        if (e.Type!="StartCasting") return;
        if (casts.Count<16384) casts.Add(e); else Truncated=true;
    }
    private static double Time(TimelineEvent e) => e.EncounterMs ?? e.ReplayMs ?? e.ElapsedMs;
    private static bool Position(Point? p) => p!=null && float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z) && p.Vector.LengthSquared()>=.01f;
    public EnvironmentRangeLayout[] Environments()
    {
        var found = new List<EnvironmentRangeLayout>();
        foreach (var skill in casts.Where(e=>e.Action!=null && e.CastSeconds is >0 and <=2 && Position(e.EffectPosition))
            .GroupBy(e=>(e.Segment,e.TerritoryId,e.Action!.Id,Data:e.Source?.DataId??0)))
        {
            if (skill.Key.TerritoryId==0 || skill.Key.Data==0) continue;
            var batches=new List<List<TimelineEvent>>();
            foreach(var cast in skill.OrderBy(Time))
            {
                if(batches.Count==0 || Time(cast)-Time(batches[^1][0])>500) batches.Add([]);
                batches[^1].Add(cast);
            }
            foreach(var batch in batches)
            {
                if(batch.Count<2 || batch.Select(e=>e.SourceId).Distinct().Count()!=batch.Count) continue;
                if(batch.Select(e=>e.Action!.Shape).Distinct().Count()!=1) continue;
                // A preview must not flatten multiple sequential resolutions into one board.
                var ends=batch.Select(e=>Time(e)+(e.CastSeconds??0)*1000).ToArray();
                if(ends.Max()-ends.Min()>150) continue;
                var first=batch[0]; var at=Time(first);
                var evidence=signals.Where(e=>e.Type=="EnvControl" && e.Environment!=null && e.Segment==first.Segment && e.TerritoryId==first.TerritoryId
                    && Time(e)>=at-30000 && Time(e)<=at-500).GroupBy(e=>e.Environment!.EventId).ToArray();
                // Competing environment domains are ambiguous; never pick the nearest one arbitrarily.
                if(evidence.Length!=1) continue;
                var env=evidence[0].OrderBy(Time).ToArray();
                var firstIndex=env.Min(e=>e.Environment!.Index);
                var open=env.Last(e=>e.Environment!.Index==firstIndex);
                var active=env.Where(e=>Time(e)>=Time(open)).GroupBy(e=>e.Environment!.Index).Select(g=>g.Last()).OrderBy(e=>e.Environment!.Index).ToArray();
                if(active.Length<3 || active.Length>32) continue;
                var cells=batch.Select(e=>new EnvironmentRangeCell(e.EffectPosition!,e.Source?.Rotation??0)).ToArray();
                if(cells.Any(c=>!float.IsFinite(c.Rotation))) continue;
                var layout=new EnvironmentRangeLayout(first.TerritoryId,evidence[0].Key,first.Action!,skill.Key.Data,
                    active.Select(e=>new EnvironmentRangeCondition(e.Environment!.Index,e.Environment.CombinedState)).ToArray(),cells,1,at-active.Max(Time))
                { ResolutionConditions=signals.Where(e=>e.Type=="EnvControl" && e.Environment?.EventId==evidence[0].Key &&
                    e.Segment==first.Segment && e.TerritoryId==first.TerritoryId && Time(e)>at-500 && Time(e)<=at)
                    .GroupBy(e=>e.Environment!.Index).Select(g=>g.Last()).Where(e=>active.Any(a=>a.Environment!.Index==e.Environment!.Index))
                    .Select(e=>new EnvironmentRangeCondition(e.Environment!.Index,e.Environment.CombinedState)).ToArray() };
                found.Add(layout);
                var helperEvents=signals.Where(e=>e.Type=="Tether" && e.Id is >0 && e.Source is {KindRaw:2,DataId:>0} && e.Target is {KindRaw:2,DataId:>0}
                    && e.Segment==first.Segment && e.TerritoryId==first.TerritoryId && Time(e)>=Time(open) && Time(e)<at-500).ToArray();
                Point? At(string? id,double time,EntityInfo entity)
                {
                    if(entity.Observation.Contains("原生",StringComparison.Ordinal) && Position(entity.Position)) return entity.Position;
                    // Older high-speed recordings used 100ms wall-time entity snapshots.
                    // A following snapshot is evidence only for this bounded relation, not a new event time.
                    return signals.Where(e=>e.Segment==first.Segment && e.Entity?.EntityId==id && Position(e.Entity!.Position)
                        && Time(e)<=time+2500).OrderBy(e=>Math.Abs(Time(e)-time)).Select(e=>e.Entity!.Position).FirstOrDefault();
                }
                var helpers=helperEvents.Select(e=>new RangeHelperLink(e.Id!.Value,e.Source!.DataId,e.Target!.DataId,
                    At(e.SourceId,Time(e),e.Source)??e.Source.Position??new(0,0,0),At(e.TargetId,Time(e),e.Target)??e.Target.Position??new(0,0,0)))
                    .Where(h=>Position(h.SourcePosition) && Position(h.TargetPosition) && Vector3.Distance(h.SourcePosition.Vector,h.TargetPosition.Vector)>.5f).Distinct().ToArray();
                if(helpers.Length>0 && helpers.Length<=16)
                {
                    var helperAt=helperEvents.Max(Time);
                    var early=env.Where(e=>Time(e)>=Time(open) && Time(e)<=helperAt+400).GroupBy(e=>e.Environment!.Index).Select(g=>g.Last()).OrderBy(e=>e.Environment!.Index).ToArray();
                    if(early.Length==active.Length && early.Select(e=>e.Environment!.Index).SequenceEqual(active.Select(e=>e.Environment!.Index)))
                        found.Add(layout with { Conditions=early.Select(e=>new EnvironmentRangeCondition(e.Environment!.Index,e.Environment.CombinedState)).ToArray(),
                            Helpers=helpers,LeadMs=at-helperAt });
                }
            }
        }
        string Signature(EnvironmentRangeLayout p) => $"{p.TerritoryId}/{p.EventId}/{p.Action.Id}/"+string.Join(';',p.Conditions.Select(c=>$"{c.Index}:{c.State}"))+
            "/"+string.Join(';',p.Helpers.Select(h=>$"{h.Id}:{h.SourceDataId}:{h.TargetDataId}:{h.SourcePosition}:{h.TargetPosition}").Order());
        string Geometry(EnvironmentRangeLayout p) => p.Action.Shape+"/"+string.Join(';',p.Cells.Select(c=>$"{MathF.Round(c.Position.X,1)}/{MathF.Round(c.Position.Y,1)}/{MathF.Round(c.Position.Z,1)}/{MathF.Round(c.Rotation,2)}").Order());
        return found.GroupBy(Signature).Where(g=>g.Select(Geometry).Distinct().Count()==1)
            .Select(g=>g.First() with { Samples=g.Count(),LeadMs=g.Min(p=>p.LeadMs) }).ToArray();
    }
    public AppearanceRange[] Appearances()
    {
        var result=new List<AppearanceRange>();
        var specialized=casts.Where(e=>e.Source is {DataId:>0} && e.Action!=null).GroupBy(e=>e.Source!.DataId)
            .Where(g=>g.Select(e=>e.Action!.Id).Distinct().Count()==1).Select(g=>g.Key).ToHashSet();
        foreach(var cast in casts.Where(e=>e.Action!=null && e.Source is {DataId:>0} && specialized.Contains(e.Source.DataId)))
        {
            if(cast.SourceId!=cast.TargetId || !Position(cast.EffectPosition)) continue;
            var spawn=signals.LastOrDefault(e=>e.Segment==cast.Segment && e.TerritoryId==cast.TerritoryId && e.Entity is {KindRaw:2}
                && (e.Type is "NpcSpawnPacket" or "EntitySpawnObserved" or "EObjSpawnPacket" or "EObjSpawnObserved")
                && e.Entity.EntityId==cast.SourceId && Time(e)<=Time(cast));
            if(spawn?.Entity?.Position is not {} point || !Position(point) || Vector3.Distance(point.Vector,cast.EffectPosition!.Vector)>.5f) continue;
            if(cast.Action!.CastType is 3 or 4 or 12 or 13 && cast.Source!=null &&
                Math.Abs(Math.IEEERemainder(cast.Source.Rotation-spawn.Entity.Rotation,Math.PI*2))>.05) continue;
            var lead=Time(cast)-Time(spawn);
            // Preloaded permanent helpers do not count as appearing at mechanism activation.
            if(lead<250 || lead>30000) continue;
            result.Add(new(cast.TerritoryId,cast.Source!.DataId,cast.Action!,1,lead,lead));
        }
        return result.GroupBy(p=>(p.TerritoryId,p.DataId,p.Action.Id)).Select(g=>g.First() with
            {Samples=g.Count(),MinLeadMs=g.Min(p=>p.MinLeadMs),MaxLeadMs=g.Max(p=>p.MaxLeadMs)}).ToArray();
    }
}
