using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using DrawPre;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Network;

if (args.Contains("--timing-only")) { TimingChecks.Run(); RangeChecks.Run(); RotationChecks.Run(); FacingChecks.Run(); GroundFireChecks.Run(); PhaseChecks.Run(); TelegraphChecks.Run(); return; }
if (args.Contains("--ui-only")) { UiChecks.Run(); WarmUiChecks.Run(); StorageChecks.Run(); return; }
if (args.Length == 2 && args[0] == "--ground-fire-fixture")
{
    Console.WriteLine(KdyDraftGenerator.Export(GroundFireChecks.Fixture(), new(), args[1]).ScriptPath); return;
}
if (args.Length == 2 && args[0] == "--phase-fixture")
{
    Console.WriteLine(KdyDraftGenerator.Export(PhaseChecks.Fixture(), new(), args[1]).ScriptPath); return;
}
if (args.Length == 2 && args[0] == "--telegraph-fixture")
{
    Console.WriteLine(KdyDraftGenerator.Export(TelegraphChecks.Fixture(), TelegraphChecks.Options(), args[1]).ScriptPath); return;
}
if (args.Length is >= 3 and <= 5 && args[0]=="--inspect-recording")
{
    var session=KdyDraftImport.Load(args[1]);
    if(args.Length==4)session=session with {Label=args[3]};
    if(args.Length==5)session=session with {Label=args[3]};
    var options=args.Length==5?new DraftOptions { GeometryRulesPath=args[4] }:new DraftOptions();
    var result=KdyDraftGenerator.Export(session,options,args[2]);
    Console.WriteLine($"Environment layouts: {session.EnvironmentRanges.Length}; rotation chains: {session.RotationSequences.Length}; ground-fire chains: {session.GroundFireSequences.Length}; output: {result.ScriptPath}");
    return;
}

Console.OutputEncoding = Encoding.UTF8;
var checks = 0;
void Check(bool condition, string message)
{
    checks++;
    if (!condition) throw new Exception("FAIL: " + message);
}
ClockStamp Stamp(long mono, double replay, uint recording = 100) =>
    new(DateTimeOffset.UnixEpoch.AddMilliseconds(mono), mono, replay, true, false, 1, 14363711, recording, 788, "测试录像");

Check(Geometry.Interpret(12, 52, 16) is { Length: 52, Width: 16 }, "spiral thrust 52x16");
Check(Geometry.Interpret(2, 6, 0).Radius == 6, "heavy impact radius 6");
Check(Geometry.Interpret(4, 10, 8).Length == null, "missing hitbox stays unknown");
Check(Geometry.Interpret(4, 10, 8, 3).Length == 13, "caster hitbox used only for appropriate cast type");
Check(Geometry.Interpret(12, 10, 8, 3).Length == 10, "type12 does not add hitbox");
Check(Geometry.Interpret(10, 18, 0).InnerRadius == null, "donut inner radius never invented");
Check(Geometry.Interpret(3, 40, 0, 2).AngleDegrees == null, "cone angle stays unknown");
Check(Geometry.Interpret(8, 50, 10).Length == null, "charge length remains dynamic");
var c = new SessionClock(Stamp(0, 10000));
Check(c.Observe(Stamp(0, 10000)) == null && c.Segment == 1, "start segment");
Check(c.Observe(Stamp(100, 10100)) == null, "forward time");
Check(c.Observe(Stamp(50, 9000)) == null && c.Segment == 1, "late old observations are not seeks");
Check(c.Observe(Stamp(150, 10100)) == null, "pause does not segment");
Check(c.Observe(Stamp(200, 5000)) != null && c.Segment == 2, "seek creates a new segment");
Check(c.Observe(Stamp(250, 6000, 101)) != null && c.Segment == 3, "new replay identity creates segment");

var ingress = new CaptureIngress(32);
ingress.Activate(1);
Parallel.For(0, 100, i => ingress.Add(new() { SessionId = 1, Stamp = Stamp(i, i), Type = "Test" }));
Check(ingress.Pending == 32 && ingress.Dropped == 68, "bounded queue reports every rejected event");
var n = 0;
while (ingress.TryRead(out _)) n++;
Check(n == 32 && ingress.Pending == 0, "all admitted observations drain");
ingress.Activate(2);
ingress.Add(new() { SessionId = 1, Stamp = Stamp(0, 0), Type = "Stale" });
Check(ingress.Pending == 0, "stale session callbacks do not leak into next recording");

var root = Path.Combine(Path.GetTempPath(), "DrawPre-tests", Guid.NewGuid().ToString("N"));
var writer = new SessionWriter(root, "中文/记录");
var action = new ActionInfo { Id = 25556, ActionType = 1, Found = true, NameZh = "螺旋刺,\"测试\"\n换行",
    NameLanguage = "ChineseSimplified", CastType = 12, EffectRangeRaw = 52, XAxisModifierRaw = 16, Shape = Geometry.Interpret(12,52,16) };
for (var i = 0; i < 1000; i++)
    Check(writer.Write(new() { Sequence = i+1, Segment = 1, ReplayMs = i, Type = "ActionEffect", Action = action,
        SourceId = "40000001", Targets = i % 2 == 0 ? [] : [new("10000001", ["0000000000000003"])] }), "writer admission");
writer.Write(new() { Type = "TargetIcon", Id = 0xE, TargetId = "10000001" });
writer.Write(new() { Type = "Tether", Id = 5, SourceId = "40000001", TargetId = "10000001", Slot = 1 });
writer.Write(new() { Type = "EntitySpawnObserved", Entity = new() { Name = "=测试", DataId = 123, Position = new(1,2,3) } });
await writer.Complete(new() { Start = Stamp(0,0), End = Stamp(2000,2000), EventCount = 1003,
    CaptureDropped = 1, Skills = [new(action) { EffectPackets = 1000 }] });
var lines = File.ReadAllLines(Path.Combine(writer.DirectoryPath, "events.jsonl"));
Check(lines.Length == 1003, "stream finalization drains all events");
using (var e = JsonDocument.Parse(lines[0]))
{
    Check(e.RootElement.GetProperty("targets").GetArrayLength() == 0, "zero-target effects retained");
    var shape = e.RootElement.GetProperty("action").GetProperty("shape");
    Check(shape.GetProperty("innerRadius").ValueKind == JsonValueKind.Null, "unknown geometry explicitly null");
    Check(e.RootElement.GetProperty("action").GetProperty("nameZh").GetString() == action.NameZh, "Chinese/newline JSON roundtrip");
}
using (var s = JsonDocument.Parse(File.ReadAllText(Path.Combine(writer.DirectoryPath, "session.json")) ))
    Check(s.RootElement.GetProperty("detectedDataLoss").GetBoolean(), "data loss persisted in session summary");
Check(File.ReadAllText(Path.Combine(writer.DirectoryPath, "skills.csv")).Contains("52\",\"16"), "length and full width in CSV");
Check(File.ReadAllText(Path.Combine(writer.DirectoryPath, "entities.csv")).Contains("'=测试"), "CSV labels escaped");
Check(File.ReadAllBytes(Path.Combine(writer.DirectoryPath, "skills.csv")).AsSpan(0,3).SequenceEqual(new byte[] {0xEF,0xBB,0xBF}), "Excel UTF8 BOM");
using (var state = JsonDocument.Parse(File.ReadAllText(Path.Combine(writer.DirectoryPath, "recording.json"))))
    Check(state.RootElement.GetProperty("state").GetString() == "finished", "finalization status written");

if (args.Length > 0)
{
    // Validate the exact SDK layouts used by native callbacks against a user-provided ARR.
    var bytes = File.ReadAllBytes(args[0]);
    Check(bytes.AsSpan(0,12).SequenceEqual("FFXIVREPLAY\0"u8), "fixture magic");
    Check(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16)) == 14363711, "fixture opcode revision");
    var offset = 0x68 + (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0x44));
    var castCount = 0; var meteorCount = 0; var towerCount = 0; var markers = 0; var links = 0; var spawns = 0;
    while (offset < bytes.Length)
    {
        var op = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset));
        var length = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset+2));
        var data = bytes.AsSpan(offset+12,length);
        if (op == 804)
        {
            var p = MemoryMarshal.Read<ActorCastPacket>(data);
            if (p.SpellId == 29564) { castCount++; Check(Math.Abs(p.CastTime - 11.7f) < .01, "tower cast layout"); }
        }
        if (op is 842 or 872 or 700 or 120 or 105)
        {
            var h = MemoryMarshal.Read<ActionEffectHandler.Header>(data);
            Check(h.NumTargets <= 32, "native effect header target count");
            if (h.ActionId == 25577) { meteorCount++; Check(h.ActionType == 1, "meteor uses Action sheet namespace"); }
            if (h.ActionId == 29564) towerCount++;
        }
        if (op == 373)
        {
            var cat = BinaryPrimitives.ReadUInt16LittleEndian(data);
            if (cat==34) markers++;
            if (cat==35) links++;
        }
        if (op==300)
        {
            var p=MemoryMarshal.Read<SpawnNpcPacket>(data);
            Check(p.Common.Position.Y is > -1000 and < 1000, "NPC common position layout");
            spawns++;
        }
        offset += 12+length;
    }
    Check(offset==bytes.Length, "fixture exact packet boundaries");
    Check(castCount==24 && towerCount==24 && meteorCount==42, "native structs reproduce audited DSR counts");
    Check(markers>0 && links>0 && spawns>0, "fixture has markers, links and NPC spawns");
    Console.WriteLine($"ARR fixture: tower casts={castCount}, tower effects={towerCount}, meteors={meteorCount}, headmarkers={markers}, tethers={links}, NPC spawns={spawns}");
}
// Exercise the real recorder projection, slot pairing, replay segmentation and final drain.
var feed = new CaptureIngress();
var recorder = new Recorder(new EmptyObjects(), () => 968, new TestCatalog(), feed, new Configuration());
recorder.Start(root, "recording-integration", Stamp(0,10000), 0);
void Control(uint source, uint category, uint p1, uint p2, uint p3, long at)
    => feed.Add(new() { SessionId = feed.SessionId, Stamp = Stamp(at,10000+at), Type = "ActorControl",
        Source = source, Category = category, Parameters = [p1,p2,p3,0,0,0,0,0], NativeIsRecorded = true });
Control(0x40000001,35,0,5,0x10000001,1);
Control(0x40000001,35,1,0x54,0x10000002,2);
Control(0x40000002,35,0,0x39,0x10000003,3);
Control(0x10000002,34,0xE,0,0,4);
Control(0x40000001,47,0,0,0,5);
Control(0x40000001,47,1,0,0,6);
Control(0x40000002,47,0,0,0,7);
Control(0x40000003,47,0,0,0,8);
feed.Add(new() { SessionId = feed.SessionId, Stamp = Stamp(9,10009), Type = "ActionEffect", Source = 0x40000001,
    ActionType = 1, ActionId = 25577, Targets = [] });
feed.Add(new() { SessionId = feed.SessionId, Stamp = Stamp(10,10010), Type = "ActionEffect", Source = 0x10000001,
    ActionType = 2, ActionId = 1049234, Targets = [] });
recorder.Update(Stamp(11,10011));
var removals = recorder.Recent.Where(e => e.Type == "TetherRemove").OrderBy(e => e.Sequence).ToArray();
Check(removals.Length == 4, "all tether cancels preserved");
Check(removals[0].Id == 5 && removals[0].TargetId == "10000001", "slot0 resolves its prior target");
Check(removals[1].Id == 0x54 && removals[1].TargetId == "10000002", "slot1 is independent");
Check(removals[2].Id == 0x39 && removals[2].TargetId == "10000003", "other source does not collide");
Check(removals[3].Id == null && removals[3].TargetId == null, "missing creation leaves cancel unresolved");
var marker = recorder.Recent.Single(e => e.Type == "TargetIcon");
Check(marker.TargetId == "10000002" && marker.Id == 0xE && marker.KdyCondition == "Id:000E", "headmarker target and KDY hex formatting");
Check(recorder.Skills.Single(s => s.Action.Id==1049234).Action.Found == false, "item identifiers not classified as skills");
Check(recorder.Skills.Single(s => s.Action.Id==25577).EffectPackets == 1, "zero target effect counted once");
feed.Add(new() { SessionId = feed.SessionId, Stamp = Stamp(20,2000), Type = "StartCasting", Source=0x40000001,ActionType=1,ActionId=25558 });
recorder.Update(Stamp(21,2001));
Check(recorder.Recent.Any(e => e.Type=="SegmentStart" && e.Segment==2), "recorder records seek segmentation");
// Accepted events pending at Stop must survive; stale next-session events must not.
feed.Add(new() { SessionId = feed.SessionId, Stamp = Stamp(22,2002), Type = "ActionEffect", Source=0x40000001,ActionType=1,ActionId=25558,Targets=[] });
recorder.Stop("test",Stamp(23,2003),0,[]);
await recorder.Saves.Last().Task;
Check(recorder.Skills.Single(s=>s.Action.Id==25558).EffectPackets==1,"stop drains queued final effect");
Check(File.Exists(Path.Combine(recorder.LastDirectory,"session.json")),"recorder writes final summary");
recorder.Start(root,"second-session",Stamp(30,2010),0);
recorder.Update(Stamp(31,2011));
Check(recorder.Skills.Count==0,"new session resets previous skill aggregate");
recorder.Stop("test",Stamp(32,2012),0,[]);
await recorder.Saves.Last().Task;

Check(ActionCatalog.IsAutoAttack(1, ""), "unnamed auto-attack category filtered");
Check(ActionCatalog.IsAutoAttack(3, "攻击"), "Boss attack in weaponskill category filtered");
Check(ActionCatalog.IsAutoAttack(1, "射击"), "ranged normal attack filtered");
Check(!ActionCatalog.IsAutoAttack(3, "阿斯卡隆之威"), "named Boss mechanic is not treated as a normal attack");
Check(!ActionCatalog.IsAutoAttack(3, "攻击准备"), "normal attack name matching is exact");
recorder.Start(root,"filtered-skills",Stamp(100,5000),0);
void Spawn(uint id, byte kind, uint owner = 0) => feed.Add(new()
{
    SessionId=feed.SessionId,Stamp=Stamp(101,5001),Type=kind==1?"PlayerSpawnPacket":"NpcSpawnPacket",Source=id,
    Entity=new(){EntityId=Ids.Hex(id),KindRaw=kind,OwnerId=owner,Name=kind==1?"点名玩家":"实体"},
});
void Skill(string type,uint source,uint action,long at,byte? kind=null) => feed.Add(new()
{
    SessionId=feed.SessionId,Stamp=Stamp(at,4900+at),Type=type,Source=source,
    ActionType=1,ActionId=action,SourceKindRaw=kind,Target=0x1FFF0001,Targets=[],
});
// ARR player IDs are remapped. A Boss with the same prefix must still be recorded.
Spawn(0x1FFF0001,1);
Spawn(0x40000101,2,0x1FFF0001);
Spawn(0x40000102,2,0x40000101);
Spawn(0x1FFF0100,2);
Skill("StartCasting",0x1FFF0001,25558,102);
Skill("ActionEffect",0x1FFF0001,25558,103);
Skill("ActionEffect",0x40000101,25558,104);
Skill("ActionEffect",0x40000102,25558,105);
Skill("ActionEffect",0x50000001,25558,106,1);
Skill("StartCasting",0x40000001,119,107);
Skill("ActionEffect",0x40000001,119,108);
foreach(var id in new uint[]{7,8,870,25531}) Skill("ActionEffect",0x40000001,id,109);
Skill("StartCasting",0x1FFF0100,25558,110);
Skill("ActionEffect",0x1FFF0100,25558,111);
// Player markers and tethers are still part of the encounter evidence.
feed.Add(new(){SessionId=feed.SessionId,Stamp=Stamp(112,5012),Type="ActorControl",Source=0x1FFF0001,
    Category=34,Parameters=[0xE,0,0,0,0,0,0,0]});
feed.Add(new(){SessionId=feed.SessionId,Stamp=Stamp(113,5013),Type="ActorControl",Source=0x40000001,
    Category=35,Parameters=[0,5,0x1FFF0001,0,0,0,0,0]});
recorder.Update(Stamp(114,5014));
var filteredStat=recorder.Skills.Single();
Check(filteredStat.Action.Id==25558 && filteredStat.Casts==1 && filteredStat.EffectPackets==1,
    "player/pet/summon/table-player/auto attacks excluded from skill totals");
Check(filteredStat.SourceIds.SetEquals(["1FFF0100"]),"ARR player/Boss classification does not use entity ID prefixes");
Check(recorder.Recent.Any(e=>e.Type=="TargetIcon" && e.TargetId=="1FFF0001"),"player headmarkers retained");
Check(recorder.Recent.Any(e=>e.Type=="Tether" && e.TargetId=="1FFF0001"),"mechanic tethers to players retained");
// Pending events go through the same filtering when the recording stops.
Skill("ActionEffect",0x1FFF0001,25558,115);
Skill("ActionEffect",0x40000001,870,116);
Skill("ActionEffect",0x1FFF0100,25558,117);
recorder.Stop("test",Stamp(118,5018),0,[]);
await recorder.Saves.Last().Task;
var exportedSkills=File.ReadLines(Path.Combine(recorder.LastDirectory,"events.jsonl"))
    .Select(line=>JsonSerializer.Deserialize<TimelineEvent>(line,JsonFormat.Compact)!)
    .Where(e=>e.Type is "StartCasting" or "ActionEffect").ToArray();
Check(exportedSkills.Length==3 && exportedSkills.All(e=>e.SourceId=="1FFF0100" && e.Action?.Id==25558),
    "exported timeline excludes all filtered actions, including final drain");
using(var report=JsonDocument.Parse(File.ReadAllText(Path.Combine(recorder.LastDirectory,"session.json"))))
{
    var stats=report.RootElement.GetProperty("skills");
    Check(stats.GetArrayLength()==1 && stats[0].GetProperty("effectPackets").GetInt32()==2,
        "exported session summary uses filtered counts");
}
var skillCsv=File.ReadAllText(Path.Combine(recorder.LastDirectory,"skills.csv"));
Check(!skillCsv.Contains("\"870\"") && !skillCsv.Contains("\"119\"") && skillCsv.Contains("\"25558\""),
    "skill CSV excludes player actions and auto attacks");
Console.WriteLine($"PASS {checks} checks. Export fixture: {writer.DirectoryPath}");
