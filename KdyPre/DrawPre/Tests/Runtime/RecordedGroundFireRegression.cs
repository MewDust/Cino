using System.Numerics;
using System.Reflection;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent;
using FFXIVClientStructs.FFXIV.Client.Game;

// Runs only the learned ground-fire plan from a user-selected generated draft.
// No assumption that the surrounding encounter was fully captured.
var type = Assembly.GetExecutingAssembly().GetTypes().Single(t => t.Namespace == "DrawPre.Generated" && !t.IsNested);
var script = Activator.CreateInstance(type); var accessory = new ScriptAccessory(); var checks = 0;
void Call(string method, params object[] args) => type.GetMethod(method)!.Invoke(script, args);
object Field(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value)!;
T Read<T>(object value, string name) => (T)Field(value, name);
void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
void Jump(double at) { var c = Field(script, "_draftClock"); c.GetType().GetField("time", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(c, at); c.GetType().GetField("lastWall", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(c, Environment.TickCount64); }
double Now() => (double)type.GetMethod("DraftNowMs", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(script, null)!;
var specs = (Array)Field(script, "_groundFireSpecs");
Check(specs.Length > 0, "The selected recording must generate a confirmed ground-fire plan.");
foreach (var spec in specs)
{
    Call("Init", accessory);
    var seed = Read<uint>(spec, "Seed"); var follow = Read<uint>(spec, "Follow"); var data = Read<uint>(spec, "Data");
    var count = Read<int>(spec, "Count"); var duration = Read<int>(spec, "Duration"); var lag = Read<int>(spec, "FirstLag"); var interval = Read<int>(spec, "Interval");
    var a = new FakeObject { EntityId = 0x40001000, GameObjectId = 0x40001000, DataId = data, Position = new(125, 0, 130) };
    accessory.Data.Objects.Clear(); accessory.Data.Objects.Add(a);
    var ev = new Event { SourceId = a.EntityId, TargetId = a.EntityId, ActionId = seed, SourceRotation = 1.2f, SourcePosition = a.Position };
    ev["SourceDataId"] = data.ToString(); ev["DurationMilliseconds"] = duration.ToString(); ev["SourcePosition"] = "provided by fake API";
    var began = Now(); Call("ReplaceDraftCast", ev, accessory); Call("Cast_" + seed, ev, accessory);
    Check(accessory.Method.Draws.Count == count + 1, "The real recorded plan must draw the complete observed path at seed time.");
    var run = ((System.Collections.IDictionary)Field(script, "_groundFireRuns"))[a.GameObjectId]!;
    var origin = Read<Vector3>(run, "Origin"); var step = Read<Vector3>(run, "Step");
    for (var i = 0; i <= count; i++)
    {
        Jump(began + duration + lag + i * interval); a.Position = origin + step * i;
        var hit = new Event { SourceId = a.EntityId, ActionId = i == 0 ? seed : follow, SourcePosition = a.Position };
        hit["SourcePosition"] = "provided by fake API"; hit["Sequence"] = (100 + i).ToString();
        Call("Effect_" + hit.ActionId, hit, accessory); Call("AdvanceGroundFire", hit, accessory);
        Check(accessory.Method.Draws.Count == count - i, "Each actual hit must consume exactly its own cell in the real recorded plan.");
    }
    Check(((System.Collections.IDictionary)Field(script, "_groundFireRuns")).Count == 0, "The real recorded route must release its state after the last hit.");
    unsafe
    {
        GameMain main = new() { CurrentTerritoryTypeId = 1, CurrentMapId = 100 }; WeatherManager weather = new() { WeatherId = 10 };
        GameMain.StaticAddressPointers.pInstance = &main; WeatherManager.StaticAddressPointers.pInstance = &weather;
        accessory.Method.Tick(); weather.WeatherId = 20; accessory.Method.Tick();
        Check((int)type.GetProperty("CurrentDraftPhase")!.GetValue(script)! == 0, "A draft with no recorded weather transitions must remain unpartitioned even when weather changes at runtime.");
        GameMain.StaticAddressPointers.pInstance = null; WeatherManager.StaticAddressPointers.pInstance = null;
    }
}
Call("Dispose"); Check(accessory.Method.Draws.Count == 0, "Disposal must leave no path drawings.");
Console.WriteLine($"{checks} selected-recording ground-fire runtime checks passed with fake APIs; encounter-wide completeness was not checked.");
