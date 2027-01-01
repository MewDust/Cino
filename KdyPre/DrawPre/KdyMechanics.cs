using System.Buffers.Binary;
using System.Globalization;

namespace DrawPre;

// Native MapEffectPacket fields; Flag/State semantics are deliberately not guessed.
public sealed record EnvironmentControlInfo(uint EventId, ushort State, ushort TimelineIndex, byte Index)
{
    public uint CombinedState => State | ((uint)TimelineIndex << 16);
    public static EnvironmentControlInfo? FromBytes(uint[]? raw)
    {
        if (raw is not { Length: 16 } || raw.Any(b => b > byte.MaxValue)) return null;
        var data = raw.Select(b => (byte)b).ToArray();
        return new(BinaryPrimitives.ReadUInt32LittleEndian(data), BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4)),
            BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6)), data[8]);
    }
}

public static class KdyEventMapping
{
    public static string? EventType(TimelineEvent e) => e.Type switch
    {
        "StartCasting" or "ActionEffect" or "TargetIcon" or "EnvControl" => e.Type,
        "StatusAddObserved" or "StatusRefreshObserved" => "StatusAdd",
        "StatusRemoveObserved" => "StatusRemove",
        "TetherRemove" or "TetherRemoveObserved" => "TetherRemove",
        "Tether" or "TetherObserved" or "TetherSpawnSnapshot" => "Tether",
        "CastCancel" => "CancelAction",
        "NpcSpawnPacket" => "AddCombatant",
        "EntitySpawnObserved" or "EntityInitial" when e.Entity?.KindRaw == 2 => "AddCombatant",
        "EntityDespawnObserved" when e.Entity?.KindRaw == 2 => "RemoveCombatant",
        "EObjSpawnPacket" or "EObjSpawnObserved" or "EObjInitial" or "EObjRemoveObserved" => "ObjectChanged",
        _ => null,
    };

    public static string[] Conditions(TimelineEvent e)
    {
        var kind = EventType(e);
        if (e.Action is { ActionType: 1 } action && kind is "StartCasting" or "ActionEffect" or "CancelAction") return [$"ActionId:{action.Id}"];
        if (e.Id is { } id && kind is "StatusAdd" or "StatusRemove") return [$"StatusID:{id}"];
        if (e.Id is { } marker && kind is "TargetIcon" or "Tether" or "TetherRemove") return [$"Id:{marker:X4}"];
        if (kind == "EnvControl" && (e.Environment ?? EnvironmentControlInfo.FromBytes(e.Parameters)) is { } env)
            return ["Index:" + env.Index.ToString(CultureInfo.InvariantCulture)];
        if (e.Entity is { DataId: > 0 } entity)
            return kind == "ObjectChanged" ? [$"DataId:{entity.DataId}", "Operate:" + (e.Type == "EObjRemoveObserved" ? "Remove" : "Add")] : [$"DataId:{entity.DataId}"];
        return [];
    }
}

public sealed record DraftStatus(uint Id, string NameZh, int Adds, int Refreshes, int Removes,
    float[] RemainingSeconds, uint[] Params, double FirstElapsedMs, double LastElapsedMs);
public sealed record DraftEnvironment(EnvironmentControlInfo Data, int Count, double FirstElapsedMs, double LastElapsedMs);

public sealed class MechanicCapture
{
    private sealed class Status(uint id, string name, double first)
    {
        public uint Id = id;
        public string Name = name;
        public int Adds, Refreshes, Removes;
        public HashSet<float> Durations = [];
        public HashSet<uint> Params = [];
        public double First = first, Last = first;
    }
    private readonly Dictionary<uint, Status> statuses = [];
    private readonly Dictionary<EnvironmentControlInfo, DraftEnvironment> environments = [];
    public bool Truncated { get; private set; }
    public int Count => statuses.Count + environments.Count;
    public void Reset() { statuses.Clear(); environments.Clear(); Truncated = false; }

    public void Observe(TimelineEvent e)
    {
        if (e.Type.StartsWith("Status", StringComparison.Ordinal) && e.Id is { } id)
        {
            if (!statuses.TryGetValue(id, out var item))
            {
                if (statuses.Count >= 2048) { Truncated = true; return; }
                statuses[id] = item = new(id, e.Note?.Split('；')[0] ?? "", e.ElapsedMs);
            }
            if (e.Type == "StatusAddObserved") item.Adds++;
            else if (e.Type == "StatusRefreshObserved") item.Refreshes++;
            else if (e.Type == "StatusRemoveObserved") item.Removes++;
            if (e.StatusRemainingSeconds is >= 0 and <= 7200 && float.IsFinite(e.StatusRemainingSeconds.Value) && item.Durations.Count < 64)
                item.Durations.Add(MathF.Round(e.StatusRemainingSeconds.Value, 2));
            if (e.Parameters is { Length: > 0 } p && item.Params.Count < 64) item.Params.Add(p[0]);
            item.Last = e.ElapsedMs;
        }
        if (e.Type != "EnvControl" || (e.Environment ?? EnvironmentControlInfo.FromBytes(e.Parameters)) is not { } env) return;
        if (environments.TryGetValue(env, out var prior)) environments[env] = prior with { Count = prior.Count + 1, LastElapsedMs = e.ElapsedMs };
        else if (environments.Count < 2048) environments[env] = new(env, 1, e.ElapsedMs, e.ElapsedMs);
        else Truncated = true;
    }

    public DraftStatus[] Statuses() => statuses.Values.OrderBy(s => s.Id).Select(s => new DraftStatus(s.Id, s.Name,
        s.Adds, s.Refreshes, s.Removes, s.Durations.Order().ToArray(), s.Params.Order().ToArray(), s.First, s.Last)).ToArray();
    public DraftEnvironment[] Environments() => environments.Values.OrderBy(e => e.Data.Index).ThenBy(e => e.Data.CombinedState).ToArray();
}
