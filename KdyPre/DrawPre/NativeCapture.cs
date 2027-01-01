using System.Numerics;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Network;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Network;

namespace DrawPre;

internal sealed unsafe class NativeCapture : IDisposable
{
    private readonly CaptureIngress ingress;
    private readonly IPluginLog log;
    private Hook<PacketDispatcher.Delegates.HandleActorCastPacket>? casts;
    private Hook<ActionEffectHandler.Delegates.Receive>? effects;
    private Hook<PacketDispatcher.Delegates.HandleActorControlPacket>? controls;
    private Hook<PacketDispatcher.Delegates.HandleSpawnNpcPacket>? npcs;
    private Hook<PacketDispatcher.Delegates.HandleSpawnPlayerPacket>? players;
    private Hook<PacketDispatcher.Delegates.HandleSpawnObjectPacket>? objects;
    private Hook<PacketDispatcher.Delegates.HandleMapEffectPacket>? maps;
    private Hook<EventObject.Delegates.PlayAnimation>? eobjAnimations;
    private readonly List<IDisposable> hooks = [];
    public Dictionary<string, string> Capabilities { get; } = [];
    public bool CoreAvailable => casts?.IsEnabled == true && effects?.IsEnabled == true && controls?.IsEnabled == true;
    public long Failures => Interlocked.Read(ref failures);
    private long failures;

    public NativeCapture(IGameInteropProvider interop, CaptureIngress ingress, IPluginLog log)
    {
        this.ingress = ingress;
        this.log = log;
        Capabilities["Helper即时位置/目标快照"]=GameObjectManager.ObjectArrays.Addresses.GetObjectByEntityId.Value!=0
            ? "已启用：读条/效果/ActorControl直接快照；缺失对象回退采样" : "不可用：对象查找未解析，回退对象表采样";
        Install(ref casts, "StartCasting", PacketDispatcher.Addresses.HandleActorCastPacket.Value, Cast);
        Install(ref effects, "ActionEffect", ActionEffectHandler.Addresses.Receive.Value, Effect);
        Install(ref controls, "TargetIcon/Tether/ActorControl", PacketDispatcher.Addresses.HandleActorControlPacket.Value, Control);
        Install(ref npcs, "NpcSpawnPacket", PacketDispatcher.Addresses.HandleSpawnNpcPacket.Value, Npc);
        Install(ref players, "PlayerSpawnPacket", PacketDispatcher.Addresses.HandleSpawnPlayerPacket.Value, Player);
        Install(ref objects, "ObjectSpawnPacket", PacketDispatcher.Addresses.HandleSpawnObjectPacket.Value, Object);
        Install(ref maps, "EnvControl", PacketDispatcher.Addresses.HandleMapEffectPacket.Value, Map);
        Install(ref eobjAnimations, "EObjAnimation", EventObject.Addresses.PlayAnimation.Value, EObjAnimation);

        void Install<T>(ref Hook<T>? field, string name, nint address, T detour) where T : Delegate
        {
            try
            {
                if (address == 0) throw new InvalidOperationException("客户端地址未解析");
                field = interop.HookFromAddress(address, detour);
                field.Enable();
                hooks.Add(field);
                Capabilities[name] = "已启用";
            }
            catch (Exception ex)
            {
                field?.Dispose();
                field = null;
                Capabilities[name] = $"不可用：{ex.Message}";
                log.Error(ex, $"DrawPre {name} hook unavailable");
            }
        }
    }

    private void Observe(Action<long, ClockStamp> action)
    {
        var id = ingress.SessionId;
        if (id == 0) return;
        try { action(id, ReplayClock.Read()); }
        catch (Exception ex)
        {
            var n = Interlocked.Increment(ref failures);
            if (n <= 3) log.Error(ex, "DrawPre observation failed; original handler continues");
        }
    }

    private void Cast(uint source, ActorCastPacket* packet)
    {
        Observe((session, stamp) =>
        {
            if (packet == null) return;
            var p = *packet;
            ingress.Add(new()
            {
                SessionId = session, Stamp = stamp, Type = "StartCasting", Source = source,
                Target = p.TargetEntityId, ActionId = p.ActionType == 1 ? p.SpellId : p.ActionId,
                SpellId = p.SpellId, ActionType = p.ActionType,
                CastSeconds = p.CastTime, OmenDelayRaw = p.OmenDelay, SourceRotation = DecodeRotation(p.RotationInt),
                SourceEntity = Snapshot(source,stamp), TargetEntity = Snapshot(p.TargetEntityId,stamp),
                EffectPosition = Point.Decode(p.PositionInt[0], p.PositionInt[1], p.PositionInt[2]),
            });
        });
        casts!.Original(source, packet);
    }

    private void Effect(uint source, Character* caster, Vector3* position, ActionEffectHandler.Header* header,
        ActionEffectHandler.TargetEffects* effectArray, GameObjectId* targets)
    {
        Observe((session, stamp) =>
        {
            if (header == null) return;
            var h = *header;
            var nativeSource = Snapshot(source,stamp);
            if(nativeSource?.KindRaw==1 || (nativeSource==null && caster!=null && caster->ObjectKind==ObjectKind.Pc)) return;
            // An unexpected count is an ABI/layout failure; never silently truncate the recording.
            if (h.NumTargets > 32) throw new InvalidDataException($"Unexpected target count {h.NumTargets}");
            var list = new List<TargetEffect>(h.NumTargets);
            if (h.NumTargets > 0 && (targets == null || effectArray == null))
                throw new InvalidDataException("Missing action-effect target/effect array");
            for (var i = 0; i < h.NumTargets; i++)
            {
                var raw = new string[8];
                for (var j = 0; j < 8; j++) raw[j] = ((ulong*)(effectArray + i))[j].ToString("X16");
                list.Add(new(Ids.Hex(targets[i].Id), raw));
            }
            ingress.Add(new()
            {
                SessionId = session, Stamp = stamp, Type = "ActionEffect", Source = source,
                Target = h.AnimationTargetId.Id, ActionId = h.ActionId, SpellId = h.SpellId,
                ActionType = h.ActionType, GlobalSequence = h.GlobalSequence,
                SourceEntity = nativeSource, TargetEntity = Snapshot(h.AnimationTargetId.Id,stamp),
                SourcePosition = nativeSource?.Position ?? (caster == null ? null : Point.From(caster->Position)),
                SourceRotation = DecodeRotation(h.RotationInt),
                SourceHitbox = nativeSource?.HitboxRadius ?? (caster == null ? null : caster->HitboxRadius),
                SourceKindRaw = nativeSource?.KindRaw ?? (caster == null ? null : (byte)caster->ObjectKind),
                SourceOwnerId = nativeSource?.OwnerId ?? (caster == null ? null : caster->OwnerId),
                EffectPosition = position == null ? null : Point.From(*position), Targets = list,
            });
        });
        effects!.Original(source, caster, position, header, effectArray, targets);
    }

    private void Control(uint source, uint category, uint p1, uint p2, uint p3, uint p4,
        uint p5, uint p6, uint p7, uint p8, GameObjectId target, bool recorded)
    {
        Observe((session, stamp) => ingress.Add(new()
        {
            SessionId = session, Stamp = stamp, Type = "ActorControl", Source = source, Target = target.Id,
            SourceEntity = Snapshot(source,stamp), TargetEntity = Snapshot(category==35 ? p3 : target.Id,stamp),
            Category = category, Parameters = [p1, p2, p3, p4, p5, p6, p7, p8], NativeIsRecorded = recorded,
        }));
        controls!.Original(source, category, p1, p2, p3, p4, p5, p6, p7, p8, target, recorded);
    }

    private static EntityInfo? Snapshot(ulong id,ClockStamp stamp)
    {
        if(!Ids.Valid(id) || id>uint.MaxValue || GameObjectManager.ObjectArrays.Addresses.GetObjectByEntityId.Value==0) return null;
        var manager=GameObjectManager.StaticAddressPointers.pInstance;
        if(manager==null) return null;
        var obj=manager->Objects.GetObjectByEntityId((uint)id);
        if(obj==null || obj->EntityId!=(uint)id) return null;
        return new() { EntityId=Ids.Hex(id),DataId=obj->BaseId,KindRaw=(byte)obj->ObjectKind,
            OwnerId=obj->OwnerId,ObjectIndex=obj->ObjectIndex,Position=Point.From(obj->Position),
            Rotation=obj->Rotation,HitboxRadius=obj->HitboxRadius,Observation="原生事件回调即时对象快照",
            Targetable=obj->GetIsTargetable(),
            ObservedUtc=stamp.Utc,ObservedReplayMs=stamp.ReplayMs };
    }

    private void Npc(uint source, SpawnNpcPacket* packet)
    {
        Observe((session, stamp) => { if (packet != null) Spawn(session, stamp, source, packet->Common, "NpcSpawnPacket"); });
        npcs!.Original(source, packet);
    }

    private void Player(uint source, SpawnPlayerPacket* packet)
    {
        Observe((session, stamp) => { if (packet != null) Spawn(session, stamp, source, packet->Common, "PlayerSpawnPacket"); });
        players!.Original(source, packet);
    }

    private void Spawn(long session, ClockStamp stamp, uint source, CommonSpawnData p, string type)
    {
        ingress.Add(new()
        {
            SessionId = session, Stamp = stamp, Type = type, Source = source,
            Entity = new()
            {
                EntityId = Ids.Hex(source), Key = Ids.Hex(source), DataId = p.BaseId, NameId = p.NameId,
                Name = p.NameString, Kind = p.ObjectKind.ToString(), KindRaw = (byte)p.ObjectKind,
                SubKind = p.SubKind, OwnerId = p.OwnerId, ObjectIndex = p.SpawnIndex,
                Position = Point.From(p.Position), Rotation = DecodeRotation(p.Rotation), Observation = type,
            },
            Parameters = [p.TetherId, p.TetherTargetId],
        });
    }

    private void Object(uint source, SpawnObjectPacket* packet)
    {
        Observe((session, stamp) =>
        {
            if (packet == null) return;
            var p = *packet;
            ingress.Add(new()
            {
                SessionId = session, Stamp = stamp, Type = p.ObjectKind == 7 ? "EObjSpawnPacket" : "ObjectSpawnPacket", Source = p.EntityId,
                Entity = new()
                {
                    EntityId = Ids.Hex(p.EntityId), Key = Ids.Hex(p.EntityId), DataId = p.BaseId,
                    Kind = ((FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind)p.ObjectKind).ToString(),
                    KindRaw = p.ObjectKind, ObjectIndex = p.ObjectIndex, OwnerId = p.OwnerId,
                    Position = Point.From(new(p.PositionX, p.PositionY, p.PositionZ)),
                    Rotation = DecodeRotation(p.Rotation), HitboxRadius = p.Radius,
                    LayoutId = p.LayoutId, GimmickId = p.GimmickId, EventState = p.EventState,
                    Targetable = p.IsTargetable, Observation = "ObjectSpawnPacket",
                }, Parameters = [p.LayoutId, p.GimmickId, p.EventState],
            });
        });
        objects!.Original(source, packet);
    }

    private void EObjAnimation(EventObject* obj, uint timelineState, uint bitmask, ulong unknown)
    {
        Observe((session, stamp) =>
        {
            if (obj == null) return;
            var o = &obj->GameObject;
            ingress.Add(new() { SessionId = session, Stamp = stamp, Type = "EObjAnimation", Source = o->EntityId,
                Entity = new() { Key = Ids.Hex(obj->GetGameObjectId().Id), GameObjectId = Ids.Hex(obj->GetGameObjectId().Id),
                    EntityId = Ids.Hex(o->EntityId), DataId = o->BaseId, Name = obj->NameString, Kind = "EventObj", KindRaw = 7,
                    Position = Point.From(o->Position), Rotation = o->Rotation, HitboxRadius = o->HitboxRadius,
                    LayoutId = o->LayoutId, GimmickId = o->GimmickId, EventState = o->EventState, ModelScale = o->Scale,
                    Observation = "原生EObj动画回调" }, Parameters = [timelineState,bitmask] });
        });
        eobjAnimations!.Original(obj,timelineState,bitmask,unknown);
    }

    private void Map(MapEffectPacket* packet)
    {
        Observe((session, stamp) =>
        {
            if (packet == null) return;
            // Preserve the known struct as raw bytes too, without assigning undocumented field meanings.
            ingress.Add(new() { SessionId = session, Stamp = stamp, Type = "EnvControl",
                Environment = new(packet->EventId, packet->State, packet->TimelineIndex, packet->Index),
                Parameters = new ReadOnlySpan<byte>(packet, sizeof(MapEffectPacket)).ToArray().Select(x => (uint)x).ToArray() });
        });
        maps!.Original(packet);
    }

    public static float DecodeRotation(ushort value) => value * (2 * MathF.PI) / 65535 - MathF.PI;
    public void Dispose()
    {
        for (var i = hooks.Count - 1; i >= 0; i--) hooks[i].Dispose();
        hooks.Clear();
    }
}
