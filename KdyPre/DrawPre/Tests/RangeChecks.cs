using DrawPre;

internal static class RangeChecks
{
    public static void Run()
    {
        var checks=0;
        void Check(bool ok,string why) {checks++;if(!ok) throw new Exception(why);}
        var action=new ActionInfo {Id=900100,ActionType=1,Found=true,NameZh="合成短读条",CastType=12,Shape=Geometry.Interpret(12,10,10)};
        var entity=new EntityInfo {EntityId="40000001",DataId=900200,KindRaw=2,Targetable=false,Position=new(100,0,100)};
        TimelineEvent Cast(double t,string source,Point position) => new() {Type="StartCasting",Segment=1,TerritoryId=1,EncounterMs=t,
            SourceId=source,TargetId=source,Source=entity with {EntityId=source},Target=entity with {EntityId=source},Action=action,CastSeconds=.7f,EffectPosition=position};
        var capture=new KdyDraftCapture();capture.Reset("合成实体",1);
        capture.Observe(new() {Type="NpcSpawnPacket",Segment=1,TerritoryId=1,EncounterMs=0,Entity=entity});
        capture.Observe(Cast(2000,entity.EntityId,entity.Position!));
        var snapshot=capture.Snapshot();
        Check(snapshot.AppearanceRanges is [{DataId:900200,Samples:1,MinLeadMs:2000}],"A direct disposable source must associate appearance with its later range.");
        Check(snapshot.Helpers.Single().Roles.Contains("出现即范围候选"),"Helper summaries must preserve the appearance role and evidence.");
        var writer=new SessionWriter(Path.Combine(Path.GetTempPath(),"DrawPre-helper-output-checks"),"synthetic");
        writer.Complete(new SessionReport {Start=new(DateTimeOffset.UnixEpoch,0,null,false,false,1,0,0,0,""),Helpers=snapshot.Helpers})
            .GetAwaiter().GetResult();
        Check(File.ReadAllText(Path.Combine(writer.DirectoryPath,"helpers.csv")).Contains("900200") &&
            File.ReadAllText(Path.Combine(writer.DirectoryPath,"session.json")).Contains("出现即范围候选"),
            "Helper associations must be persisted in both CSV and the session report.");
        capture.Reset("合成预加载",1);
        capture.Observe(new() {Type="NpcSpawnPacket",Segment=1,TerritoryId=1,EncounterMs=0,Entity=entity});
        capture.Observe(Cast(100000,entity.EntityId,entity.Position!));
        Check(capture.Snapshot().AppearanceRanges.Length==0,"A preloaded helper must not be treated as a newly activated danger zone.");
        var mixed=new DraftSkill {Action=action with {CastType=13,OmenPath="gl_fan090_1bf",Shape=Geometry.Interpret(13,40,0)},
            Casts=2,CastPositionSamples=2,Anchors=["Source","EffectPosition"]};
        Check(KdyDraftGenerator.Plan(mixed) is {HasDrawing:true,Anchor:"EffectPosition"},"Consistent packet positions must rescue mixed cache-derived source labels.");
        var targeted=new DraftSkill {Action=action with {CastType=2,Shape=Geometry.Interpret(2,5,0)},Casts=2,
            ExplicitPlayerTargetCasts=2,Anchors=["Target","EffectPosition"]};
        Check(KdyDraftGenerator.Plan(targeted) is {HasDrawing:true,Anchor:"Target"},"Explicit cast targets must not disappear because sampled positions lag.");
        capture.Reset("合成分波",1);
        for(byte index=0;index<3;index++) capture.Observe(new() {Type="EnvControl",Segment=1,TerritoryId=1,EncounterMs=500+index*100,
            Environment=new(900300,1,2,index)});
        capture.Observe(Cast(2000,"40000001",new(100,0,100)));
        capture.Observe(Cast(2250,"40000002",new(110,0,100)));
        Check(capture.Snapshot().EnvironmentRanges.Length==0,"Environment previews must not flatten sequential resolution waves into a simultaneous board.");
        Console.WriteLine($"{checks} synthetic appearance/association checks passed.");
    }
}
