using System.Numerics;

namespace DrawPre;

public sealed record RotationSequence(ActionInfo SeedAction,uint FollowActionId,string FollowName,uint SourceDataId,
    uint MarkerId,uint MarkerDataId,float StepRadians,float HeaderOffset,int IntervalMs,int Steps,int Samples);

// A sequence needs the same source instance, fixed origin, one unambiguous
// follow-up ID, repeated measured turns and a spatially associated direction marker.
// Names and encounter IDs never participate in learning.
internal sealed class RotationSequenceCapture
{
    private readonly List<TimelineEvent> events=[];
    public bool Truncated { get; private set; }
    public void Reset(){events.Clear();Truncated=false;}
    public void Observe(TimelineEvent e)
    {
        if(e.Type is not ("StartCasting" or "ActionEffect" or "TargetIcon" or "CastCancel" or "SegmentStart" or "EntityDespawnObserved"))return;
        if(events.Count<16384)events.Add(e);else Truncated=true;
    }
    private static double Time(TimelineEvent e)=>e.EncounterMs??e.ReplayMs??e.ElapsedMs;
    private static double Angle(double a)=>Math.IEEERemainder(a,Math.PI*2);
    private static bool Near(Point? a,Point? b)=>a!=null&&b!=null&&float.IsFinite(a.X)&&float.IsFinite(b.X)&&
        Vector3.Distance(a.Vector,b.Vector)<=.5f;
    public RotationSequence[] Snapshot()
    {
        var found=new List<RotationSequence>();
        foreach(var seed in events.Where(e=>e.Type=="StartCasting"&&e.Action is {CastType:3 or 13,Shape.AngleDegrees:>0,Shape.AngleConflict:false}&&
            e.CastSeconds is >0 and <30&&e.Source is {KindRaw:2,DataId:>0}&&e.SourceId==e.TargetId))
        {
            var at=Time(seed);var end=at+seed.CastSeconds!.Value*1000;
            var first=events.FirstOrDefault(e=>e.Type=="ActionEffect"&&e.Segment==seed.Segment&&e.SourceId==seed.SourceId&&
                e.Action?.Id==seed.Action!.Id&&Time(e)>=end-50&&Time(e)<=end+1000);
            if(first?.Source==null||!Near(seed.Source!.Position,first.Source.Position))continue;
            if(events.Any(e=>e.Segment==seed.Segment&&e.SourceId==seed.SourceId&&Time(e)>at&&Time(e)<=Time(first)&&
                e.Type is "StartCasting" or "CastCancel" or "EntityDespawnObserved"))continue;
            var until=events.Where(e=>e.Segment==seed.Segment&&e.SourceId==seed.SourceId&&Time(e)>Time(first)&&
                e.Type is "StartCasting" or "CastCancel" or "EntityDespawnObserved").Select(Time).DefaultIfEmpty(Time(first)+20000).Min();
            var hits=events.Where(e=>e.Type=="ActionEffect"&&e.Segment==seed.Segment&&e.SourceId==seed.SourceId&&
                Time(e)>Time(first)+200&&Time(e)<until&&Time(e)<=Time(first)+20000).OrderBy(Time)
                .DistinctBy(e=>(e.GlobalSequence,e.Action?.Id,At:Math.Round(Time(e)/50))).ToArray();
            if(hits.Length is <3 or >16||hits.Any(e=>e.Action==null||e.Action.Id==seed.Action!.Id)||hits.Select(e=>e.Action!.Id).Distinct().Count()!=1)continue;
            if(hits.Any(e=>e.Action!.CastType!=seed.Action!.CastType||e.Action.EffectRangeRaw!=seed.Action.EffectRangeRaw||
                e.Action.XAxisModifierRaw!=seed.Action.XAxisModifierRaw||e.Source?.DataId!=seed.Source.DataId||e.Action.Shape.AngleConflict||
                (e.Action.Shape.AngleDegrees.HasValue&&Math.Abs(e.Action.Shape.AngleDegrees.Value-seed.Action.Shape.AngleDegrees!.Value)>.01f)||
                !Near(seed.Source.Position,e.Source?.Position)))continue;
            var angles=hits.Prepend(first).Select(e=>(double)e.Source!.Rotation).ToArray();
            var turns=angles.Zip(angles.Skip(1),(a,b)=>Angle(b-a)).ToArray();
            var intervals=hits.Prepend(first).Select(Time).Zip(hits.Select(Time),(a,b)=>b-a).ToArray();
            var step=turns.Average();var interval=intervals.Average();
            if(!double.IsFinite(step)||Math.Abs(step)<.05||Math.Abs(step)>Math.PI/2+.01||turns.Any(t=>Math.Abs(t-step)>.02)||
                intervals.Any(t=>t<400||t>5000||Math.Abs(t-interval)>120))continue;
            var markers=events.Where(e=>e.Type=="TargetIcon"&&e.Segment==seed.Segment&&e.TerritoryId==seed.TerritoryId&&e.Id is >0&&
                Math.Abs(Time(e)-at)<=300&&e.Target is {KindRaw:2,DataId:>0}&&Near(e.Target.Position,seed.Source.Position)).ToArray();
            if(markers.Length!=1)continue;
            var offset=Angle(seed.Source.Rotation-first.Source.Rotation);
            if(Math.Abs(Math.Sin(offset))>.02)continue; // zero or a measured opposite helper, never an arbitrary facing guess
            found.Add(new(seed.Action!,hits[0].Action!.Id,hits[0].Action!.NameZh,seed.Source.DataId,markers[0].Id!.Value,
                markers[0].Target!.DataId,(float)step,(float)offset,(int)Math.Floor(intervals.Min()),hits.Length,1));
        }
        return found.GroupBy(s=>(s.SeedAction.Id,s.SourceDataId,s.MarkerId,s.MarkerDataId))
            .Where(g=>g.Select(s=>(s.FollowActionId,s.Steps,Step:Math.Round(s.StepRadians,2),Offset:Math.Round(s.HeaderOffset,2))).Distinct().Count()==1)
            .Select(g=>g.First() with {Samples=g.Count(),IntervalMs=g.Min(s=>s.IntervalMs)}).ToArray();
    }
}
