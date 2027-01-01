using System.Numerics;
using System.Text.RegularExpressions;

namespace KodakkuAssist.Script
{
    public sealed class ScriptTypeAttribute(string name,uint[] territorys,string guid,string version,string author,string note) : Attribute;
    public sealed class ScriptMethodAttribute(string name,KodakkuAssist.Module.GameEvent.EventTypeEnum eventType,string[] eventCondition=null,bool userControl=true) : Attribute
    { public string[] Conditions { get; }=eventCondition??[]; }
    public sealed class UserSettingAttribute(string name) : Attribute;
    public sealed class ScriptAccessory
    {
        public FakeData Data { get; }=new();
        public FakeMethods Method { get; }=new();
    }
    public sealed class FakeObject
    {
        public nint Address { get; set; }=1;
        public byte ObjectKind { get; set; }=2;
        public ulong GameObjectId { get; set; }
        public uint EntityId { get; set; }
        public uint DataId { get; set; }
        public Vector3 Position { get; set; }
        public float Rotation { get; set; }
    }
    public sealed class FakeData
    {
        public List<FakeObject> Objects { get; }=[];
        public Vector4 DefaultDangerColor { get; }=Vector4.One;
        public KodakkuAssist.Module.Draw.DrawProperties GetDefaultDrawProperties()=>new();
    }
    public sealed class FakeMethods
    {
        private Action frame;
        public Dictionary<string,KodakkuAssist.Module.Draw.DrawProperties> Draws { get; }=[];
        public string RegistFrameworkUpdateAction(Action action,bool onMainThread,string registrationKey) { frame=action; return registrationKey; }
        public void UnregistFrameworkUpdateAction(string id) { frame=null; }
        public void SendDraw(KodakkuAssist.Module.Draw.DrawModeEnum mode,KodakkuAssist.Module.Draw.DrawTypeEnum type,KodakkuAssist.Module.Draw.DrawProperties dp) => Draws[dp.Name]=dp.Clone();
        public void RemoveDraw(string pattern) { foreach(var key in Draws.Keys.Where(k=>Regex.IsMatch(k,pattern)).ToArray()) Draws.Remove(key); }
        public void Tick()=>frame?.Invoke();
    }
}
namespace KodakkuAssist.Module.GameEvent
{
    public enum EventTypeEnum { StartCasting,ActionEffect,AddCombatant,RemoveCombatant,CancelAction,TargetIcon,Tether,TetherRemove,EnvControl,ObjectChanged,StatusAdd,StatusRemove }
    public sealed class Event
    {
        private readonly Dictionary<string,string> values=[];
        public string this[string name] { get=>values.GetValueOrDefault(name,""); set=>values[name]=value; }
        public uint ActionId { get; set; }
        public ulong SourceId { get; set; }
        public ulong TargetId { get; set; }
        public Vector3 EffectPosition { get; set; }
        public Vector3 SourcePosition { get; set; }
        public float SourceRotation { get; set; }
    }
}
namespace KodakkuAssist.Module.Draw
{
    public enum DrawTypeEnum { Circle,Rect,Fan,Donut }
    public enum DrawModeEnum { Default }
    public sealed class DrawProperties
    {
        public string Name { get; set; }
        public ulong Owner { get; set; }
        public ulong TargetObject { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Offset { get; set; }
        public Vector2 Scale { get; set; }
        public Vector2 InnerScale { get; set; }
        public float Radian { get; set; }
        public float Rotation { get; set; }
        public bool FixRotation { get; set; }
        public Vector4 Color { get; set; }
        public int Delay { get; set; }
        public int DestoryAt { get; set; }
        public DrawProperties Clone()=>(DrawProperties)MemberwiseClone();
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public unsafe struct GameMain
    {
        public uint CurrentTerritoryTypeId, CurrentMapId;
        public static class StaticAddressPointers { public static GameMain* pInstance { get; set; } }
    }
    public unsafe struct WeatherManager
    {
        public byte WeatherId;
        public byte GetCurrentWeather()=>WeatherId;
        public static class StaticAddressPointers { public static WeatherManager* pInstance { get; set; } }
        public static class MemberFunctionPointers { public static void* GetCurrentWeather=>null; }
    }
    [Flags] public enum ContentsReplayPlaybackControl { InPlayback=1,Paused=2 }
    public unsafe struct ContentsReplayManager
    {
        public ContentsReplayPlaybackControl PlaybackControls;
        public float PositionMs,PlaybackSpeed;
        public ReplayHeader Header;
        public struct ReplayHeader { public uint Timestamp; }
        public static class StaticAddressPointers { public static ContentsReplayManager* pInstance=>null; }
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game.Object { public struct GameObject { public byte EventState; } }
