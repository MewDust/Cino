using System.Numerics;
using System.Reflection;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent;

var type=Assembly.GetExecutingAssembly().GetTypes().Single(t=>t.Namespace=="DrawPre.Generated"&&!t.IsNested);
var script=Activator.CreateInstance(type);var accessory=new ScriptAccessory();var checks=0;
void Call(string name,params object[] args)=>type.GetMethod(name)!.Invoke(script,args);
object Field(string name)=>type.GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(script)!;
void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
double Now()=>(double)type.GetMethod("DraftNowMs",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(script,null)!;
void Jump(double at)
{
    var clock=Field("_draftClock");
    clock.GetType().GetField("time",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(clock,at);
    clock.GetType().GetField("lastWall",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(clock,Environment.TickCount64);
}
FakeObject Obj(uint id,Vector3 pos)=>new(){EntityId=id,GameObjectId=id,DataId=9020,Position=pos};
Event Cast(FakeObject obj,uint action,int ms,float rotation=0)
{
    var ev=new Event{SourceId=obj.EntityId,TargetId=obj.EntityId,ActionId=action,SourcePosition=obj.Position,SourceRotation=rotation};
    ev["SourceDataId"]=obj.DataId.ToString();ev["DurationMilliseconds"]=ms.ToString();ev["SourcePosition"]="provided by fake API";
    Call("ReplaceDraftCast",ev,accessory);Call("Cast_"+action,ev,accessory);return ev;
}
void TickAt(double at){Jump(at);accessory.Method.Tick();}
int Count()=>accessory.Method.Draws.Count;
Call("Init",accessory);
var source=Obj(0x40000100,new(100,0,100));accessory.Data.Objects.Add(source);
var start=Now();Cast(source,33385,10700);
accessory.Method.Tick();
Check(Count()==1&&accessory.Method.Draws.Values.Single().Scale==new Vector2(20),"The expanded circle must be visible at its evidenced full radius from the cast start.");
TickAt(start+10699);Check(Count()==1,"The maximum-envelope warning must remain through its full growth window.");
TickAt(start+10700);var pending=(System.Collections.IDictionary)Field("_pending");var deadline=pending.Count==0?0:(double)pending.Values.Cast<object>().Single().GetType().GetField("End")!.GetValue(pending.Values.Cast<object>().Single())!;
Check(Count()==0,$"The full envelope must clear at its cast deadline; start={start:0.0}, now={Now():0.0}, deadline={deadline:0.0}, draws={Count()}, pending={pending.Count}.");
start=Now();Cast(source,33392,2700);
accessory.Method.Tick();
Check(Count()==1&&accessory.Method.Draws.Values.Single().Scale==new Vector2(8)&&accessory.Method.Draws.Values.Single().Offset.Z==-35,"The earlier offset omen must draw immediately and independently.");
TickAt(start+3999);Check(Count()==1,"The earlier omen keeps its separately evidenced four-second lifetime.");
TickAt(start+4000);Check(Count()==0,"The earlier omen clears independently of later helper fans.");
Call("Init",accessory);
var left=Obj(0x40000101,new(100,0,100));var right=Obj(0x40000102,new(100,0,100));accessory.Data.Objects.AddRange([left,right]);
start=Now();Cast(left,33393,3700,0);Cast(right,33393,3700,MathF.PI);
Check(Count()==0,"Helper fans must not appear immediately when their 2.7-second warning delay has not elapsed.");
TickAt(start+2699);Check(Count()==0,"Delayed helper fans must remain absent just before their warning time.");
TickAt(start+2700);Check(Count()==2&&accessory.Method.Draws.Values.All(d=>d.Scale==new Vector2(20)),"Each helper's own fan appears at its offset and overlapping fans coexist.");
TickAt(start+3699);Check(Count()==2,"Both independent fan windows remain visible until their own end.");
TickAt(start+3700);Check(Count()==0,"Both helpers expire at the measured one-second window boundary.");
Call("Init",accessory);start=Now();Cast(left,33393,3700,0);Cast(right,33393,3700,MathF.PI);
TickAt(start+2700);Jump(start+3750);Call("Effect_33393",new Event{SourceId=left.EntityId,ActionId=33393},accessory);
Check(Count()==1&&accessory.Method.Draws.Values.Single().Rotation==MathF.PI,"A source-specific effect cannot clear another helper's fan.");
Call("Dispose");Check(Count()==0,"Disposal clears all delayed helper ranges.");
Console.WriteLine($"{checks} generated maximum-envelope/delayed-overlap runtime checks passed with fake APIs.");
