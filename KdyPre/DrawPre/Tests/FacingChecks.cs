using DrawPre;

internal static class FacingChecks
{
    public static void Run()
    {
        var checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        var actor=new EntityInfo{EntityId="40000001",DataId=900100,KindRaw=2,Position=new(100,0,100)};
        TimelineEvent Cast(string id,uint action,float rotation,double at=1000)=>new(){Type="StartCasting",Segment=1,TerritoryId=1,EncounterMs=at,SourceId=id,
            Source=actor with {EntityId=id,Rotation=rotation},CastSeconds=3,Action=new(){Id=action,CastType=13},SourceObjectRotation=0,PacketSourceRotation=rotation};
        CastFacingRelation[] Learn(params TimelineEvent[] rows){var capture=new CastFacingCapture();foreach(var e in rows){capture.ObserveObject(e);capture.ObserveCast(e);}return capture.Snapshot();}
        var a=Cast("40000001",900201,0);var b=Cast("40000002",900202,-MathF.PI);
        Check(Learn(a,b) is {Length:2},"Distinct packet directions with identical object facings must preserve both casting directions.");
        Check(Learn(a,b).Single(r=>r.ActionId==900202).ObjectOffset>3,"Rear correction must be measured from observations, not action ID tables.");
        Check(Learn(a,b with {PacketSourceRotation=0,Source=b.Source! with {Rotation=0}}).Length==0,"Ordinary same-direction casts must not invent a rear danger zone.");
        Check(Learn(a,b with {SourceObjectRotation=-MathF.PI}).Length==0,"Already independent object directions must not learn an alias correction.");
        Check(Learn(a,b with {EncounterMs=2000}).Length==0,"Different cast batches must not be paired.");
        Check(Learn(a,b with {Source=b.Source! with {Position=new(120,0,100)}}).Length==0,"Spatially separate casts must not be treated as one front/back origin.");
        var snapshot=new TimelineEvent{Type="EntityUpdate",Segment=1,TerritoryId=1,EncounterMs=900,Entity=actor};
        Check(Learn(snapshot,snapshot with {Entity=actor with {EntityId="40000002"}},a with {SourceObjectRotation=null},b with {SourceObjectRotation=null}).Length==2,"Old recordings may use a recent same-instance object snapshot as explicit supporting evidence.");
        Check(Learn(a with {SourceObjectRotation=null},b with {SourceObjectRotation=null}).Length==0,"No object-facing evidence means no automatic correction.");
        Console.WriteLine($"{checks} synthetic cast-facing checks passed.");
    }
}
