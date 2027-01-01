using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DrawPre;

public static class JsonFormat
{
    public static readonly JsonSerializerOptions Compact = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };
    public static readonly JsonSerializerOptions Pretty = new(Compact) { WriteIndented = true };
}

public sealed record Point(float X, float Y, float Z)
{
    public static Point? From(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z)
        ? new(v.X, v.Y, v.Z) : null;
    [JsonIgnore] public Vector3 Vector => new(X, Y, Z);
    public static Point Decode(ushort x, ushort y, ushort z) => new(
        x * 2000f / 65535 - 1000, y * 2000f / 65535 - 1000, z * 2000f / 65535 - 1000);
}

public sealed record ClockStamp(DateTimeOffset Utc, long MonotonicMs, double? ReplayMs,
    bool InReplay, bool Paused, float Speed, uint Revision, uint RecordingTimestamp,
    ushort ContentFinderId, string ReplayTitle)
{
    public double? EncounterMs { get; init; }
    public double? RawReplayPosition { get; init; }
    public double? ReplayUnitScale { get; init; }
    public int TimebaseEpoch { get; init; }
    public uint? MapId { get; init; }
    public byte? WeatherId { get; init; }
}

public sealed record EntityInfo
{
    public string Key { get; init; } = "";
    public string EntityId { get; init; } = "00000000";
    public string? GameObjectId { get; init; }
    public uint DataId { get; init; }
    public uint NameId { get; init; }
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "";
    public byte KindRaw { get; init; }
    public byte SubKind { get; init; }
    public ushort? ObjectIndex { get; init; }
    public uint OwnerId { get; init; }
    public Point? Position { get; init; }
    public float Rotation { get; init; }
    public float? HitboxRadius { get; init; }
    public uint? LayoutId { get; init; }
    public uint? GimmickId { get; init; }
    public byte? EventState { get; init; }
    public float? ModelScale { get; init; }
    public bool IsEObj => KindRaw == 7;
    public bool? Targetable { get; init; }
    public bool? Dead { get; init; }
    public string? TargetId { get; init; }
    public string Observation { get; init; } = "";
    public DateTimeOffset? ObservedUtc { get; init; }
    public double? ObservedReplayMs { get; init; }
}

public sealed record ShapeInfo(string Shape, float? Length, float? Width, float? Radius,
    float? InnerRadius, float? AngleDegrees, string Basis, string Note)
{
    public string AngleBasis { get; init; } = "";
    public bool AngleConflict { get; init; }
}

public sealed record ActionInfo
{
    public uint Id { get; init; }
    public byte ActionType { get; init; }
    public string NameZh { get; init; } = "";
    public string NameLanguage { get; init; } = "";
    public bool Found { get; init; }
    public bool IsPlayerAction { get; init; }
    public uint? ActionCategoryId { get; init; }
    public bool IsAutoAttack { get; init; }
    public byte? CastType { get; init; }
    public byte? EffectRangeRaw { get; init; }
    public byte? XAxisModifierRaw { get; init; }
    public sbyte? TargetSelectionRangeRaw { get; init; }
    public float? SheetCastSeconds { get; init; }
    public uint? OmenId { get; init; }
    public string? OmenPath { get; init; }
    public string? OmenAllyPath { get; init; }
    public uint? OmenAltId { get; init; }
    public string? OmenAltPath { get; init; }
    public string? OmenAltAllyPath { get; init; }
    public ShapeInfo Shape { get; init; } = Geometry.Unknown;
}

public sealed record TargetEffect(string TargetId, string[] EffectsRawHex);
public sealed record RawObservation
{
    public EntityInfo? SourceEntity { get; init; }
    public EntityInfo? TargetEntity { get; init; }
    public long SessionId { get; init; }
    public required ClockStamp Stamp { get; init; }
    public required string Type { get; init; }
    public uint Source { get; init; }
    public ulong Target { get; init; }
    public uint ActionId { get; init; }
    public ushort SpellId { get; init; }
    public byte ActionType { get; init; }
    public float? CastSeconds { get; init; }
    public byte? OmenDelayRaw { get; init; }
    public uint? GlobalSequence { get; init; }
    public Point? EffectPosition { get; init; }
    public Point? SourcePosition { get; init; }
    public float? SourceRotation { get; init; }
    public float? SourceHitbox { get; init; }
    public byte? SourceKindRaw { get; init; }
    public uint? SourceOwnerId { get; init; }
    public uint Category { get; init; }
    public uint[]? Parameters { get; init; }
    public bool? NativeIsRecorded { get; init; }
    public EntityInfo? Entity { get; init; }
    public List<TargetEffect>? Targets { get; init; }
    public EObjRangeEvidence? EObjRange { get; init; }
    public EnvironmentControlInfo? Environment { get; init; }
}

public sealed record TimelineEvent
{
    public uint? MapId { get; init; }
    public byte? WeatherId { get; init; }
    public float? PacketSourceRotation { get; init; }
    public float? SourceObjectRotation { get; init; }
    public long Sequence { get; init; }
    public int Segment { get; init; }
    public double ElapsedMs { get; init; }
    public double? ReplayMs { get; init; }
    public double? EncounterMs { get; init; }
    public DateTimeOffset Utc { get; init; }
    public uint TerritoryId { get; init; }
    public ClockStamp? Playback { get; init; }
    public bool SourceIsPlayer { get; init; }
    public bool TargetIsPlayer { get; init; }
    public int PlayerTargetCount { get; init; }
    public string? RangeAnchorHint { get; init; }
    public required string Type { get; init; }
    public string? SourceId { get; init; }
    public string? TargetId { get; init; }
    public EntityInfo? Source { get; init; }
    public EntityInfo? Target { get; init; }
    public EntityInfo? Entity { get; init; }
    public ActionInfo? Action { get; init; }
    public ushort? SpellId { get; init; }
    public float? CastSeconds { get; init; }
    public byte? OmenDelayRaw { get; init; }
    public float? StatusRemainingSeconds { get; init; }
    public uint? GlobalSequence { get; init; }
    public Point? EffectPosition { get; init; }
    public string? PositionBasis { get; init; }
    public List<TargetEffect>? Targets { get; init; }
    public EObjRangeEvidence? EObjRange { get; init; }
    public EnvironmentControlInfo? Environment { get; init; }
    public uint? Id { get; init; }
    public uint? Slot { get; init; }
    public uint? Category { get; init; }
    public uint[]? Parameters { get; init; }
    public bool? NativeIsRecorded { get; init; }
    public string? Note { get; init; }
    public string? KdyEventType => KdyEventMapping.EventType(this);
    public string[] KdyConditions => KdyEventMapping.Conditions(this);
    public string? KdyCondition => KdyConditions.FirstOrDefault();
}

public sealed class SkillSummary(ActionInfo action)
{
    public ActionInfo Action { get; } = action;
    public int Casts { get; set; }
    public int EffectPackets { get; set; }
    public int TargetEntries { get; set; }
    public double FirstMs { get; set; }
    public double LastMs { get; set; }
    public HashSet<string> SourceIds { get; } = [];
    public HashSet<float> LengthCandidates { get; } = [];
    public HashSet<float> WidthCandidates { get; } = [];
    public HashSet<float> RadiusCandidates { get; } = [];
    public void ObserveShape(ShapeInfo shape)
    {
        if (shape.Length.HasValue) LengthCandidates.Add(shape.Length.Value);
        if (shape.Width.HasValue) WidthCandidates.Add(shape.Width.Value);
        if (shape.Radius.HasValue) RadiusCandidates.Add(shape.Radius.Value);
    }
}

public static class Ids
{
    public static string Hex(ulong id) => id.ToString("X8", CultureInfo.InvariantCulture);
    public static ulong Parse(string id) => ulong.TryParse(id, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n) ? n : 0;
    public static bool Valid(ulong id) => id != 0 && id != 0xE0000000 && (id >> 56) != 0xFF;
}
