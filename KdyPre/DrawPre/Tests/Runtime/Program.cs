using System.Numerics;
using System.Reflection;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent;

// Executes only a newly generated draft against fake APIs. No game, native plugin,
// reference script, original replay or player identity is loaded by this harness.
var type=Assembly.GetExecutingAssembly().GetTypes().Single(t=>t.Namespace=="DrawPre.Generated" && !t.IsNested);
var script=Activator.CreateInstance(type);
var accessory=new ScriptAccessory();
void Invoke(string method,params object[] values)=>type.GetMethod(method)!.Invoke(script,values);
T Field<T>(object value,string name)
{
    var field=value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
    return (T)(field!=null ? field.GetValue(value) : value.GetType().GetProperty(name)!.GetValue(value))!;
}
var checks=0;
void Check(bool condition,string message) { checks++; if(!condition) throw new Exception(message); }
Invoke("Init",accessory);
var layouts=Field<Array>(script,"_environmentLayouts").Cast<object>().ToArray();
var exchange=layouts.First(l=>Field<Array>(l,"Helpers").Length>0);
var indices=Field<byte[]>(exchange,"Indices"); var states=Field<uint[]>(exchange,"States");
void EmitEnvironment(bool hex=false)
{
    for(var i=0;i<indices.Length;i++)
    {
        var ev=new Event(); ev["Index"]=indices[i].ToString(); ev["Flag"]=hex?states[i].ToString("X8"):states[i].ToString();
        Invoke("ObserveEnvironmentRange",ev,accessory);
    }
}
EmitEnvironment();
Check(accessory.Method.Draws.Count==8,"Board activation must show eight danger cells before any cast.");
var initial=accessory.Method.Draws.Values.Select(dp=>dp.Position).ToHashSet();
uint actor=0x40000100;
var helpers=Field<Array>(exchange,"Helpers").Cast<object>().ToArray();
var helperEvents=new List<Event>();
for(var i=0;i<helpers.Length;i++)
{
    var h=helpers[i];
    var source=new FakeObject { EntityId=actor++,DataId=Field<uint>(h,"SourceData"),Position=Field<Vector3>(h,"SourcePosition") }; source.GameObjectId=source.EntityId;
    var target=new FakeObject { EntityId=actor++,DataId=Field<uint>(h,"TargetData"),Position=Field<Vector3>(h,"TargetPosition") }; target.GameObjectId=target.EntityId;
    accessory.Data.Objects.AddRange([source,target]);
    var ev=new Event {SourceId=target.GameObjectId,TargetId=source.GameObjectId}; ev["Id"]=Field<uint>(h,"Id").ToString("X4");
    helperEvents.Add(ev);
    Invoke("ObserveRangeHelper",ev,accessory); // Reverse direction must describe the same swap pair.
    if(i+1<helpers.Length) Check(accessory.Method.Draws.Count==0,"A partial exchange must not retain the old board.");
}
Check(accessory.Method.Draws.Count==8,"Complete helper links must update the board before the short cast.");
var final=accessory.Method.Draws.Values.Select(dp=>dp.Position).ToHashSet();
Check(!initial.SetEquals(final),"Exchange helpers must change the danger cells.");
var expected=Field<Array>(exchange,"Cells").Cast<object>().Select(c=>Field<Vector3>(c,"Item1")).ToHashSet();
Check(final.SetEquals(expected),"The predicted exchanged board must match the observed final cells.");
foreach(var ev in helperEvents) Invoke("RemoveRangeHelper",ev,accessory);
Check(accessory.Method.Draws.Count==0,"Ending exchange links must not resurrect the old unswapped board.");
var completed=layouts.First(l=>Field<Array>(l,"Helpers").Length==0 &&
    Field<Array>(l,"Cells").Cast<object>().Select(c=>Field<Vector3>(c,"Item1")).ToHashSet().SetEquals(expected));
var completedIndices=Field<byte[]>(completed,"Indices");var completedStates=Field<uint[]>(completed,"States");
for(var i=1;i<completedIndices.Length;i++)
{
    var ev=new Event(); ev["Index"]=completedIndices[i].ToString();ev["Flag"]=completedStates[i].ToString();
    Invoke("ObserveEnvironmentRange",ev,accessory);
}
Check(accessory.Method.Draws.Count==8 && expected.SetEquals(accessory.Method.Draws.Values.Select(dp=>dp.Position)),"Final environment states must resume the correct board after links finish.");
EmitEnvironment(hex:true);
Check(accessory.Method.Draws.Count==8,"A fresh activation must clear old helper links and accept hexadecimal state fields.");
Check(initial.SetEquals(accessory.Method.Draws.Values.Select(dp=>dp.Position)),"A fresh activation must restore the correct unswapped board.");
var action=Field<uint>(exchange,"Action");
var sourceCondition=type.GetMethod("Cast_"+action)!.GetCustomAttribute<ScriptMethodAttribute>()!.Conditions.Single(c=>c.StartsWith("SourceDataId:"));
var sourceData=uint.Parse(sourceCondition.Split(':')[1]);
foreach(var cell in expected)
{
    var obj=new FakeObject {EntityId=actor++,DataId=sourceData,Position=cell}; obj.GameObjectId=obj.EntityId; accessory.Data.Objects.Add(obj);
    var ev=new Event {ActionId=action,SourceId=obj.EntityId,TargetId=obj.EntityId,EffectPosition=cell};
    ev["DurationMilliseconds"]="700";ev["SourceDataId"]=obj.DataId.ToString();
    Invoke("ReplaceDraftCast",ev,accessory); Invoke("Cast_"+action,ev,accessory);
}
accessory.Method.Tick();
Check(accessory.Method.Draws.Count==8 && accessory.Method.Draws.Keys.All(k=>!k.Contains("_Env_")),"Short casts must take over without duplicate previews.");
Invoke("Dispose");
Check(accessory.Method.Draws.Count==0,"Unloading the draft must remove every preview and cast range.");
Console.WriteLine($"{checks} generated-runtime board/helper/handoff checks passed using fake APIs.");
