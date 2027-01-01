using System.Numerics;

namespace DrawPre;

public sealed record CastFacingRelation(uint ActionId,uint SourceDataId,uint OtherActionId,uint OtherDataId,
    float RelativeRadians,float ObjectOffset,int Samples);

// Co-located casts can have distinct packet directions but equal object facings.
// Learn the difference from observations, without encounter or action ID rules.
internal sealed class CastFacingCapture
{
    private readonly List<TimelineEvent> casts=[],objects=[];
    public bool Truncated { get; private set; }
    public void Reset(){casts.Clear();objects.Clear();Truncated=false;}
    public void ObserveObject(TimelineEvent e)
    {
        if(e.Entity is not {KindRaw:2,Position:not null})return;
        if(objects.Count<16384)objects.Add(e);else Truncated=true;
    }
    public void ObserveCast(TimelineEvent e)
    {
        if(e.Type!="StartCasting"||e.Action?.CastType is not (3 or 4 or 12 or 13)||e.Source is not {KindRaw:2,DataId:>0,Position:not null})return;
        if(casts.Count<16384)casts.Add(e);else Truncated=true;
    }
    private static double Time(TimelineEvent e)=>e.EncounterMs??e.ReplayMs??e.ElapsedMs;
    private static float Wrap(float angle)
    {
        var value=(float)Math.IEEERemainder(angle,Math.PI*2);
        return Math.Abs(Math.Abs(value)-MathF.PI)<.01f?MathF.PI:value;
    }
    private static int Before(TimelineEvent[] rows,double at)
    {
        var low=0;var high=rows.Length;
        while(low<high){var middle=(low+high)/2;if(Time(rows[middle])<=at)low=middle+1;else high=middle;}
        return low-1;
    }
    private static float? ObjectFacing(TimelineEvent cast,Dictionary<(int,uint,string),TimelineEvent[]> index)
    {
        if(cast.SourceObjectRotation is {} direct&&float.IsFinite(direct))return direct;
        if(!index.TryGetValue((cast.Segment,cast.TerritoryId,cast.SourceId??""),out var rows))return null;
        var at=Before(rows,Time(cast));if(at<0)return null;
        var prior=rows[at];
        return Time(cast)-Time(prior)<=250&&Vector3.Distance(prior.Entity!.Position!.Vector,cast.Source!.Position!.Vector)<=.5f?prior.Entity.Rotation:null;
    }
    public CastFacingRelation[] Snapshot()
    {
        var found=new List<CastFacingRelation>();
        var index=objects.GroupBy(e=>(e.Segment,e.TerritoryId,e.Entity!.EntityId)).ToDictionary(g=>g.Key,g=>g.OrderBy(Time).ToArray());
        var batches=casts.Select(e=>(Cast:e,Object:ObjectFacing(e,index),Packet:e.PacketSourceRotation??e.Source!.Rotation))
            .Where(e=>e.Object.HasValue&&float.IsFinite(e.Object.Value)&&float.IsFinite(e.Packet))
            .GroupBy(e=>(e.Cast.Segment,e.Cast.TerritoryId,e.Cast.Source!.DataId,e.Cast.Action!.CastType));
        foreach(var batch in batches)
        {
            var rows=batch.OrderBy(e=>Time(e.Cast)).ToArray();
            for(var i=0;i<rows.Length;i++)
                for(var j=i+1;j<rows.Length&&Time(rows[j].Cast)-Time(rows[i].Cast)<=150;j++)
                {
                    var a=rows[i];var b=rows[j];
                    if(a.Cast.SourceId==b.Cast.SourceId||a.Cast.Action!.Id==b.Cast.Action!.Id||a.Cast.CastSeconds is not >0||
                        Math.Abs((a.Cast.CastSeconds??0)-(b.Cast.CastSeconds??0))>=.05f||
                        Vector3.Distance(a.Cast.Source!.Position!.Vector,b.Cast.Source!.Position!.Vector)>.5f||
                        Math.Abs(Wrap(a.Object!.Value-b.Object!.Value))>.02f)continue;
                    var relative=Wrap(a.Packet-b.Packet);if(Math.Abs(relative)<.05f)continue;
                    found.Add(new(a.Cast.Action.Id,a.Cast.Source.DataId,b.Cast.Action.Id,b.Cast.Source.DataId,relative,Wrap(a.Packet-a.Object.Value),1));
                    found.Add(new(b.Cast.Action.Id,b.Cast.Source.DataId,a.Cast.Action.Id,a.Cast.Source.DataId,Wrap(-relative),Wrap(b.Packet-b.Object.Value),1));
                }
        }
        return found.GroupBy(r=>(r.ActionId,r.SourceDataId,r.OtherActionId,r.OtherDataId))
            .Where(g=>g.All(r=>Math.Abs(Wrap(r.ObjectOffset-g.First().ObjectOffset))<.02f&&Math.Abs(Wrap(r.RelativeRadians-g.First().RelativeRadians))<.02f))
            .Where(g=>g.Count()>=2||Math.Abs(Math.Sin(g.First().ObjectOffset))<.02)
            .Select(g=>g.First() with {Samples=g.Count()}).ToArray();
    }
}
