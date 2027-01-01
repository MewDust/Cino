using DrawPre;

internal static class TelegraphChecks
{
    private static ShapeInfo Circle(float radius) => new("圆形",null,null,radius,null,null,"合成最大包络证据","");
    private static ActionInfo Ability(uint id,string name,byte castType,float range,string shape) => new()
    {
        Id=id,NameZh=name,ActionType=1,Found=true,CastType=castType,EffectRangeRaw=(byte)range,
        Shape=shape=="Fan" ? new("扇形",range,null,null,null,20,"合成Omen","") : Circle(range),
    };
    private static DraftSkill Skill(ActionInfo action,float duration,uint data) => new()
    {
        Action=action,Casts=2,Effects=2,CastSeconds=[duration],Shapes=[action.Shape],Anchors=["Source"],
        SourceDataIds=[data],Territories=[1],
        Windows=[new(1,1000,1000+duration*1000){SourceId="40000001",SourceDataId=data,EffectAtMs=1000+duration*1000+250},
            new(1,10000,10000+duration*1000){SourceId="40000002",SourceDataId=data,EffectAtMs=10000+duration*1000+250}],
    };
    public static DraftSkillRule[] Rules() =>
    [
        new(){ActionId=33385,NameZh="空降",Enabled=true,Shape="Circle",Radius=20,Anchor="Target",MaximumEnvelope=true,SourceDataIds=[9020],Evidence="合成：完整最大半径已经确认。"},
        new(){ActionId=33392,NameZh="分割之羽",Enabled=true,Shape="Circle",Radius=8,Anchor="Target",Offset=new Point(0,0,-35),WarningDurationMs=4000,SourceDataIds=[16153],Evidence="合成：前置圆区在起手显示，持续4秒。"},
        new(){ActionId=33393,NameZh="分割之羽",Enabled=true,Shape="Fan",Radius=20,AngleDegrees=20,Anchor="Source",WarningDelayMs=2700,WarningDurationMs=1000,ConcurrentRanges=true,SourceDataIds=[9020],Evidence="合成：每个helper后段显示，危险窗口允许重叠。"},
    ];
    public static DraftOptions Options() => new() { SkillRules=Rules(), ScriptName="合成荒天之狱2" };
    public static DraftSession Fixture() => new("合成荒天之狱2",[1],
    [
        Skill(Ability(33385,"空降",2,4,"Circle"),10.7f,9020),
        Skill(Ability(33392,"分割之羽",1,0,"Unknown"),2.7f,16153),
        Skill(Ability(33393,"分割之羽",13,50,"Fan"),3.7f,9020),
    ],[],[],[],true,[]);
    public static void Run()
    {
        var checks=0;
        void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        var options=DraftRules.Load(Options());
        var generated=KdyDraftGenerator.Generate(Fixture(),options).Source;
        Check(generated.Contains("最大危险包络：按有依据的最终Circle尺寸从起手显示"),"A maximum-envelope rule must explicitly state start-time full-size drawing.");
        Check(generated.Contains("dp.Scale = new Vector2(20f)"),"The maximum circle must use the evidenced final radius instead of the smaller sheet base.");
        Check(generated.Contains("dp.Offset = new Vector3(0f, 0f, -35f)"),"The secondary omen's local offset must remain separate from the following sweep.");
        Check(generated.Contains("dp.Radian = 20f * MathF.PI / 180"),"Each sweep helper needs the rule's angle.");
        Check(generated.Contains("now, 1000, 2700"),"A delayed warning must begin at its configured cast-relative time and last its evidenced duration.");
        var inferredWindow=KdyDraftGenerator.Generate(Fixture(),new DraftOptions { SkillRules=Rules().Select(r=>r.ActionId==33393?r with {WarningDurationMs=null}:r).ToArray() }).Source;
        Check(inferredWindow.Contains("now, Math.Max(1, duration - 2700), 2700"),"An omitted warning lifetime must end at the cast deadline.");
        Check(generated.Contains("Manual_Concurrent_33393_")&&generated.Contains("允许危险预警窗口重叠"),"Independent helper ranges must bypass exclusive sequential-wave grouping.");
        var invalid=false;try{DraftRules.Load(new(){SkillRules=[new(){ActionId=33385,Enabled=true,MaximumEnvelope=true,Evidence="无尺寸"}]});}catch(InvalidDataException){invalid=true;}
        Check(invalid,"Maximum envelopes without an evidenced, complete size must fail closed.");
        invalid=false;try{DraftRules.Load(new(){SkillRules=[new(){ActionId=33393,Enabled=true,WarningDelayMs=-1,Evidence="invalid"}]});}catch(InvalidDataException){invalid=true;}
        Check(invalid,"Negative telegraph delays must fail validation.");
        Console.WriteLine($"{checks} synthetic maximum-envelope/delayed-overlap checks passed.");
    }
}
