using System.Numerics;
using System.Reflection;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent;

// Reproduces the backend's equal object snapshots, rather than injecting the
// two different packet directions that the old test incorrectly assumed.
var type=Assembly.GetExecutingAssembly().GetTypes().Single(t=>t.Namespace=="DrawPre.Generated"&&!t.IsNested);
var script=Activator.CreateInstance(type);var accessory=new ScriptAccessory();var checks=0;
void Call(string method,params object[] args)=>type.GetMethod(method)!.Invoke(script,args);
object Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(value)??value.GetType().GetProperty(name)!.GetValue(value)!;
void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
double Now()=>(double)type.GetMethod("DraftNowMs",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(script,null)!;
void Jump(double at){var c=Field(script,"_draftClock");c.GetType().GetField("time",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(c,at);c.GetType().GetField("lastWall",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(c,Environment.TickCount64);}
var boss=new FakeObject{EntityId=0x40000100,GameObjectId=0x40000100,DataId=14901,Position=new(100,0,100)};
var front=new FakeObject{EntityId=0x40000101,GameObjectId=0x40000101,DataId=9020,Position=boss.Position};
var back=new FakeObject{EntityId=0x40000102,GameObjectId=0x40000102,DataId=9020,Position=boss.Position};
accessory.Data.Objects.AddRange([boss,front,back]);
void Start(bool packets=false,bool rearFirst=false)
{
    Call("Init",accessory);
    var marker=new Event{SourceId=boss.EntityId,TargetId=boss.EntityId};marker["Id"]="00A8";Call("TrackRotationMarker",marker,accessory);
    void Cast(FakeObject obj,uint action,float rotation)
    {
        var ev=new Event{SourceId=obj.EntityId,TargetId=obj.EntityId,ActionId=action,SourceRotation=rotation};ev["DurationMilliseconds"]="4700";ev["SourceDataId"]="9020";
        Call("TrackRotationCast",ev,accessory);Call("Cast_"+action,ev,accessory);
    }
    if(rearFirst)Cast(back,31253,packets?-MathF.PI:0);
    Cast(front,31252,0);
    if(!rearFirst)Cast(back,31253,packets?-MathF.PI:0);
    accessory.Method.Tick();
}
float Facing(uint action)=>accessory.Method.Draws.Single(p=>p.Key.Contains("_"+action+"_")).Value.Rotation;
Start();
Check(accessory.Method.Draws.Count==2,"Both source instances must remain separate drawings.");
Check(Math.Abs(Facing(31252))<.001f,"The already-correct forward fan must stay unchanged.");
Check(Math.Abs(Math.Abs(Facing(31253))-MathF.PI)<.01f,"Equal KDY object-facing snapshots must still produce a rear fan from packet evidence.");
Start(rearFirst:true);Check(Math.Abs(Math.Abs(Facing(31253))-MathF.PI)<.01f,"Cast packet arrival order must not change the rear direction.");
Start(packets:true);Check(Math.Abs(Math.Abs(Facing(31253))-MathF.PI)<.01f,"A backend already providing packet directions must not receive a second 180 degree correction.");
Start();Jump(Now()+5000);
Call("AdvanceRotation",new Event{SourceId=front.EntityId,ActionId=31252,SourceRotation=0},accessory);
Call("AdvanceRotation",new Event{SourceId=back.EntityId,ActionId=31253,SourceRotation=0},accessory);accessory.Method.Tick();
var fans=accessory.Method.Draws.Where(p=>p.Key.Contains("Rotation_")).Select(p=>p.Value.Rotation).ToArray();
Check(fans.Length==2,"Both rotation chains must survive equal KDY start-facing snapshots.");
Check(Math.Abs(Math.Abs(Math.IEEERemainder(fans[0]-fans[1],Math.PI*2))-Math.PI)<.01f,"The next wave must preserve front/back separation without changing the rotation step.");
Jump(Now()+1600);Call("AdvanceRotation",new Event{SourceId=front.EntityId,ActionId=31254,SourceRotation=MathF.PI/4},accessory);
Call("AdvanceRotation",new Event{SourceId=back.EntityId,ActionId=31255,SourceRotation=MathF.PI/4},accessory);
Check(accessory.Method.Draws.Keys.Count(k=>k.Contains("Rotation_"))==2,"Actual continuation effects must keep both validated rotation chains.");
Call("Dispose");Check(accessory.Method.Draws.Count==0,"All corrected drawings must be released on unload.");
Console.WriteLine($"{checks} backend-facing/front-back regression checks passed.");
