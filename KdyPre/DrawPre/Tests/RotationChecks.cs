using DrawPre;

internal static class RotationChecks
{
    public static void Run()
    {
        var checks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        var seed=new ActionInfo{Id=900501,ActionType=1,CastType=13,EffectRangeRaw=40,XAxisModifierRaw=0,
            Shape=new("扇形",40,null,null,null,45,"合成Omen",""),Found=true};
        var follow=seed with {Id=900502,Shape=seed.Shape with {AngleDegrees=null}};
        var actor=new EntityInfo{EntityId="40000001",KindRaw=2,DataId=900601,Position=new(100,0,100)};
        TimelineEvent Hit(double at,ActionInfo action,float rotation)=>new(){Type="ActionEffect",Segment=1,TerritoryId=1,EncounterMs=at,
            SourceId=actor.EntityId,TargetId=actor.EntityId,Action=action,Source=actor with {Rotation=rotation}};
        List<TimelineEvent> Samples()=>[
            new(){Type="TargetIcon",Segment=1,TerritoryId=1,EncounterMs=1000,Id=900701,Target=actor with {DataId=900602}},
            new(){Type="StartCasting",Segment=1,TerritoryId=1,EncounterMs=1000,CastSeconds=3,SourceId=actor.EntityId,TargetId=actor.EntityId,Source=actor,Action=seed},
            Hit(4300,seed,0),Hit(5900,follow,.5f),Hit(7500,follow,1),Hit(9100,follow,1.5f)];
        RotationSequence[] Learn(List<TimelineEvent> values){var c=new RotationSequenceCapture();foreach(var e in values.OrderBy(e=>e.EncounterMs))c.Observe(e);return c.Snapshot();}
        Check(Learn(Samples()) is [{FollowActionId:900502,Steps:3,IntervalMs:1600}],"Stable same-instance turns with a direction marker must form a sequence.");
        var changed=Samples();changed.RemoveAt(0);Check(Learn(changed).Length==0,"Missing direction signals cannot borrow a recorded turn direction.");
        changed=Samples();changed[^1]=Hit(9100,follow,1.8f);Check(Learn(changed).Length==0,"Irregular turning must remain unpredicted.");
        changed=Samples();changed[^1]=Hit(9600,follow,1.5f);Check(Learn(changed).Length==0,"Irregular intervals must remain unpredicted.");
        changed=Samples();changed[^1]=Hit(9100,follow with {Shape=follow.Shape with {AngleDegrees=90}},1.5f);
        Check(Learn(changed).Length==0,"A known conflicting follow-up angle must never be overwritten by the seed's angle.");
        changed=Samples();changed.Add(new(){Type="CastCancel",Segment=1,TerritoryId=1,SourceId=actor.EntityId,EncounterMs=2000});
        Check(Learn(changed).Length==0,"Cancelled seed casts must not establish a rotating continuation.");
        changed=Samples();changed[^1]=Hit(9100,follow,1.5f) with {SourceId="40000002"};
        Check(Learn(changed).Length==0,"A different source instance cannot supply missing continuation samples.");
        Console.WriteLine($"{checks} synthetic rotation-learning checks passed.");
    }
}
