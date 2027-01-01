using System.Numerics;
using System.Reflection;
using KodakkuAssist.Script;
using KodakkuAssist.Module.GameEvent;
using FFXIVClientStructs.FFXIV.Client.Game;

var type = Assembly.GetExecutingAssembly().GetTypes().Single(t => t.Namespace == "DrawPre.Generated" && !t.IsNested);
var script = Activator.CreateInstance(type); var accessory = new ScriptAccessory(); var checks = 0;
void Call(string method, params object[] args) => type.GetMethod(method)!.Invoke(script, args);
object Field(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value)!;
void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
double Now() => (double)type.GetMethod("DraftNowMs", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(script, null)!;
void Jump(double at) { var c = Field(script, "_draftClock"); c.GetType().GetField("time", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(c, at); c.GetType().GetField("lastWall", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(c, Environment.TickCount64); }
var a = new FakeObject { EntityId = 0x40000001, GameObjectId = 0x40000001, DataId = 900901, Position = new(100, 0, 100) };
var b = new FakeObject { EntityId = 0x40000002, GameObjectId = 0x40000002, DataId = 900901, Position = new(120, 0, 100) };
var ordinary = new FakeObject { EntityId = 0x40000003, GameObjectId = 0x40000003, DataId = 900903, Position = new(140, 0, 100) };
var later = new FakeObject { EntityId = 0x40000004, GameObjectId = 0x40000004, DataId = 900903, Position = new(160, 0, 100) };
accessory.Data.Objects.AddRange([a, b, ordinary, later]);
Event Cast(FakeObject obj, uint action = 900801, int duration = 3000, float rotation = MathF.PI / 2)
{
    var ev = new Event { SourceId = obj.EntityId, TargetId = obj.EntityId, ActionId = action, SourceRotation = rotation, SourcePosition = obj.Position };
    ev["SourceDataId"] = obj.DataId.ToString(); ev["DurationMilliseconds"] = duration.ToString(); ev["SourcePosition"] = "provided by fake API";
    Call("ReplaceDraftCast", ev, accessory); Call("Cast_" + action, ev, accessory); return ev;
}
void Hit(FakeObject obj, int step, double first, string sequence, bool eventPosition = true)
{
    var position = new Vector3(obj == a ? 100 : 120, 0, 100) + Vector3.UnitX * (step * 7);
    obj.Position = position;
    Jump(first + step * 1250);
    var ev = new Event { SourceId = obj.EntityId, ActionId = step == 0 ? 900801u : 900802u, SourcePosition = position };
    if (eventPosition) ev["SourcePosition"] = "provided by fake API";
    ev["Sequence"] = sequence;
    Call("Effect_" + ev.ActionId, ev, accessory); Call("AdvanceGroundFire", ev, accessory);
}
void Start()
{
    Call("Init", accessory); a.Position = new(100, 0, 100); b.Position = new(120, 0, 100);
}
int Draws() => accessory.Method.Draws.Count;
unsafe
{
    GameMain main = new() { CurrentTerritoryTypeId = 1, CurrentMapId = 100 };
    WeatherManager weather = new() { WeatherId = 10 };
    GameMain.StaticAddressPointers.pInstance = &main; WeatherManager.StaticAddressPointers.pInstance = &weather;
    Start(); var began = Now(); Cast(a);
    Check(Draws() == 8, "The seed cast must immediately display the origin and seven measured future cells.");
    Check(accessory.Method.Draws.Values.Select(d => d.Position.X).Order().SequenceEqual(Enumerable.Range(0, 8).Select(i => 100f + i * 7)), "Future cells must use the live origin and facing.");
    Check(accessory.Method.Draws.Values.All(d => d.Owner == 0 && d.Scale == new Vector2(7)), "Each cell must remain fixed at its own measured position.");
    Jump(began + 3010); accessory.Method.Tick();
    Check(Draws() == 8, "The cast end must not erase the whole stepping route before the resolution packet.");
    var first = began + 3300; Hit(a, 0, first, "100");
    Check(Draws() == 7 && accessory.Method.Draws.Values.All(d => d.Position.X > 100), "The seed resolution must remove only the origin cell.");
    Hit(a, 0, first, "100"); Check(Draws() == 7, "Duplicate seed packets cannot consume a future cell.");
    Hit(a, 1, first, "101"); Check(Draws() == 6, "A follow-up resolution must remove exactly one cell.");
    Hit(a, 1, first, "102"); Check(Draws() == 6, "Repeated position packets with a different sequence still cannot consume the next cell.");
    for (var i = 2; i <= 7; i++) Hit(a, i, first, (100 + i).ToString());
    Check(Draws() == 0, "The last actual resolution must consume the last predicted cell.");
    Start(); began = Now(); Cast(a); Cast(b);
    Check(Draws() == 16, "Parallel ground-fire actors need independent complete routes.");
    Hit(a, 0, began + 3300, "200"); Check(Draws() == 15, "One actor's hit cannot erase any other route.");
    Call("CancelDraftCast", new Event { SourceId = a.EntityId }, accessory);
    Check(Draws() == 8, "Cancellation must clear only the cancelled actor's remaining cells.");
    Call("RemoveDraftActor", new Event { SourceId = b.EntityId }, accessory);
    Check(Draws() == 0, "Actor removal must clear all its future cells.");
    Start(); Cast(a); Cast(a, 900803);
    Check(Draws() == 0, "A replacement cast must remove the obsolete route immediately.");
    accessory.Method.Tick(); Check(Draws() == 1, "An ordinary replacement range must retain its existing lifecycle.");
    Start(); Cast(a); type.GetProperty("EnableGroundFireSequences")!.SetValue(script, false); accessory.Method.Tick();
    Check(Draws() == 0, "Disabling the prediction must remove all existing cells.");
    type.GetProperty("EnableGroundFireSequences")!.SetValue(script, true);
    Start(); began = Now(); Cast(a); Jump(began + 4300); accessory.Method.Tick();
    Check(Draws() == 7, "A missing origin packet must expire only its own cell as a fallback.");
    Jump(began + 15000); accessory.Method.Tick(); Check(Draws() == 0, "Missing packets cannot leave permanent path drawings.");
    Start(); began = Now(); Cast(a); Hit(a, 0, began + 3300, "0"); Hit(a, 1, began + 3300, "0", false);
    Check(Draws() == 6, "Unknown zero sequences must use position matching and the object-position fallback.");
    Start(); Cast(ordinary, 900803, 3000); Cast(later, 900803, 5000); accessory.Method.Tick();
    Check(Draws() == 1, "Ordinary staggered AOEs must still display only their earliest wave.");
    Jump(Now() + 3100); accessory.Method.Tick(); Check(Draws() == 1, "The second ordinary wave must appear after the first expires.");
    Start(); Cast(a); accessory.Method.Tick(); weather.WeatherId = 20; accessory.Method.Tick();
    Check(Draws() == 0 && (int)type.GetProperty("CurrentDraftPhase")!.GetValue(script)! == 2, "A same-map weather change must enter P2 and clear every P1 cell.");
    Cast(a); Check(Draws() == 0, "A P1-only skill cannot create a route in P2.");
    Cast(ordinary, 900804); accessory.Method.Tick(); Check(Draws() == 1, "P2-only skills must activate in P2.");
    accessory.Method.Tick(); Check((int)type.GetProperty("CurrentDraftPhase")!.GetValue(script)! == 2, "Repeated weather cannot repeatedly increment P.");
    main.CurrentMapId = 200; weather.WeatherId = 30; accessory.Method.Tick();
    Check((int)type.GetProperty("CurrentDraftPhase")!.GetValue(script)! == 2, "Changing maps and weather together must not create another P.");
    weather.WeatherId = 40; accessory.Method.Tick();
    Check((int)type.GetProperty("CurrentDraftPhase")!.GetValue(script)! == 3 && Draws() == 0, "A subsequent weather change on the new fixed map enters P3 and clears P2 drawings.");
    main.CurrentMapId = 100; weather.WeatherId = 20; Start(); accessory.Method.Tick();
    Check((int)type.GetProperty("CurrentDraftPhase")!.GetValue(script)! == 2, "Loading in a unique recorded weather context can safely align to P2.");
    weather.WeatherId = 10; accessory.Method.Tick();
    Check((int)type.GetProperty("CurrentDraftPhase")!.GetValue(script)! == 3, "A weather reversion is a new P, not a rewind.");
    Start(); Cast(a); accessory.Method.Tick(); Jump(Now() - 1000); accessory.Method.Tick();
    Check(Draws() == 0, "A backward replay clock jump must clear stale paths and phase state.");
    Cast(a); Call("Dispose"); Check(Draws() == 0, "Unloading must remove all remaining cells.");
    GameMain.StaticAddressPointers.pInstance = null; WeatherManager.StaticAddressPointers.pInstance = null;
}
Console.WriteLine($"{checks} generated ground-fire/phase runtime checks passed with fake APIs.");
