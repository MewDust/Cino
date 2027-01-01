using System.Numerics;
using System.Reflection;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent;

var type=Assembly.GetExecutingAssembly().GetTypes().Single(t=>t.Namespace=="DrawPre.Generated"&&!t.IsNested);
var script=Activator.CreateInstance(type);var accessory=new ScriptAccessory();var checks=0;
void Call(string method,params object[] args)=>type.GetMethod(method)!.Invoke(script,args);
object Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(value)??value.GetType().GetProperty(name)!.GetValue(value)!;
void Set(object value,string name,object field)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.SetValue(value,field);
void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
double Now()=>(double)type.GetMethod("DraftNowMs",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(script,null)!;
void Jump(double ms){var clock=Field(script,"_draftClock");Set(clock,"time",ms);Set(clock,"lastWall",Environment.TickCount64);}
Call("Init",accessory);
var layout=((Array)Field(script,"_environmentLayouts")).GetValue(0)!;
var indices=(byte[])Field(layout,"Indices");var states=(uint[])Field(layout,"States");
for(var i=0;i<indices.Length;i++)
{
    var ev=new Event();ev["Index"]=indices[i].ToString();ev["State"]=states[i].ToString();ev["Flag"]=(states[i]&65535).ToString();
    Call("ObserveEnvironmentRange",ev,accessory);
}
Check(accessory.Method.Draws.Count==8,"Full packet State must win over ushort Flag and display the first board immediately.");
foreach(var pair in (Dictionary<byte,uint>)Field(layout,"Resolution"))
{
    var ev=new Event();ev["Index"]=pair.Key.ToString();ev["State"]=pair.Value.ToString();Call("ObserveEnvironmentRange",ev,accessory);
}
Check(accessory.Method.Draws.Count==8,"Resolution pre-signal must not erase the preview before the short cast takes over.");
Jump(Now()+600);accessory.Method.Tick();
Check(accessory.Method.Draws.Count==0,"A missing handoff must expire rather than retain the danger board indefinitely.");
Call("Init",accessory);
var boss=new FakeObject{EntityId=0x40000100,GameObjectId=0x40000100,DataId=14901,Position=new(100,0,100)};
var left=new FakeObject{EntityId=0x40000101,GameObjectId=0x40000101,DataId=9020,Position=boss.Position};
var right=new FakeObject{EntityId=0x40000102,GameObjectId=0x40000102,DataId=9020,Position=boss.Position};
accessory.Data.Objects.AddRange([boss,left,right]);
var marker=new Event{SourceId=boss.EntityId,TargetId=boss.EntityId};marker["Id"]="00A8";Call("TrackRotationMarker",marker,accessory);
void Seed(FakeObject obj,uint action,float rotation)
{
    var ev=new Event{SourceId=obj.EntityId,TargetId=obj.EntityId,ActionId=action,SourceRotation=rotation};ev["SourceDataId"]="9020";ev["DurationMilliseconds"]="4700";
    Call("TrackRotationCast",ev,accessory);
}
Seed(left,31252,0);Seed(right,31253,-MathF.PI);
void Hit(FakeObject obj,uint action,float rotation)=>Call("AdvanceRotation",new Event{SourceId=obj.EntityId,ActionId=action,SourceRotation=rotation},accessory);
Jump(Now()+4700);Hit(left,31252,0);Hit(right,31253,0);
Check(accessory.Method.Draws.Count==2,"Initial effects must preview exactly the next two fans, never every rotation at once.");
var rotations=accessory.Method.Draws.Values.Select(d=>d.Rotation).ToArray();
Check(Math.Abs(Math.Abs(Math.IEEERemainder(rotations[0]-rotations[1],Math.PI*2))-Math.PI)<.01,"Opposing seed casts must retain their measured 180 degree offset.");
Hit(left,31254,MathF.PI/4);Check(accessory.Method.Draws.Count==2,"Per-target duplicates must not advance or remove a rotation.");
for(var step=1;step<=7;step++)
{
    Jump(Now()+1570);Hit(left,31254,step*MathF.PI/4);Hit(right,31255,step*MathF.PI/4);
    Check(accessory.Method.Draws.Count==(step==7?0:2),"Each effect advances one wave and the seventh leaves no extra fan.");
}
Call("Init",accessory);Seed(left,31252,0);Jump(Now()+4700);Hit(left,31252,0);
Check(accessory.Method.Draws.Count==0,"An unobserved/missing direction marker must not borrow the recorded rotation pattern.");
Call("TrackRotationMarker",marker,accessory);Seed(left,31252,0);Jump(Now()+4700);Hit(left,31252,0);Jump(Now()+1570);Hit(left,31254,-MathF.PI/4);
Check(accessory.Method.Draws.Count==0,"An actual turn contradicting the learned direction must stop prediction.");
Call("TrackRotationMarker",marker,accessory);Seed(left,31252,0);Jump(Now()+4700);Hit(left,31252,0);Call("CancelDraftCast",new Event{SourceId=left.EntityId},accessory);
Check(accessory.Method.Draws.Count==0,"Cancellation must remove the active next-wave fan.");
Call("TrackRotationMarker",marker,accessory);Seed(left,31252,0);Jump(Now()+4700);Hit(left,31252,0);
var replacement=new Event{SourceId=boss.EntityId,TargetId=boss.EntityId};replacement["Id"]="00A7";Call("TrackRotationMarker",replacement,accessory);
Check(accessory.Method.Draws.Count==0,"An unobserved replacement direction marker must invalidate a running prediction immediately.");
Call("Dispose");Check(accessory.Method.Draws.Count==0,"Unload must remove all generated ranges.");
Console.WriteLine($"{checks} generated first-board/rotation regression checks passed with fake APIs.");
