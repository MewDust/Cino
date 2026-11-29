using FFXIVClientStructs.FFXIV.Client.Game;

namespace AutoTreasureHunt;

/// <summary>
/// Read-only runtime snapshot exposed through Dalamud's built-in MCP server.
/// </summary>
public static unsafe class SoloTreeMcpDiagnostics
{
    private static SoloTreeAutomationController? controller;
    private static SoloTreePacketCapture? capture;

    internal static void Attach(SoloTreeAutomationController value, SoloTreePacketCapture packetCapture)
    {
        controller = value;
        capture = packetCapture;
    }

    internal static void Detach(SoloTreeAutomationController value)
    {
        if (ReferenceEquals(controller, value))
        {
            controller = null;
            capture = null;
        }
    }

    /// <summary>
    /// Returns the current Solo Tree state and recent event packets without changing game state.
    /// Call through object_access using the method id returned by describe.
    /// </summary>
    public static SoloTreeMcpSnapshot GetSnapshot(int maxPackets = 64)
    {
        maxPackets = Math.Clamp(maxPackets, 1, 256);

        var currentController = controller;
        var currentCapture = capture;
        var packets = currentCapture?.Snapshot()
            .Where(packet => packet.EventId == 0x00240006 && packet.Scene == 14)
            .TakeLast(maxPackets)
            .Select(packet => new SoloTreeMcpPacket(
                packet.Sequence,
                packet.CapturedAt,
                packet.Direction,
                packet.Kind,
                packet.Subtype,
                packet.Parameters,
                packet.Opcode,
                packet.DeclaredLength,
                packet.RawPacketHex))
            .ToArray() ?? Array.Empty<SoloTreeMcpPacket>();

        uint? currentBalance = null;
        var inventory = InventoryManager.Instance();
        if (inventory != null)
            currentBalance = inventory->GetGoldSaucerCoin();

        var before = currentController?.HasBalanceBeforeSettlement == true
            ? currentController.BalanceBeforeSettlement
            : (int?)null;
        var delta = currentBalance.HasValue && before.HasValue
            ? (long)currentBalance.Value - before.Value
            : (long?)null;

        return new SoloTreeMcpSnapshot(
            Available: currentController is not null && currentCapture is not null,
            Enabled: currentController?.Enabled ?? false,
            Stage: currentController?.StageName ?? "Unavailable",
            Status: currentController?.Status ?? "自动流程尚未构造",
            EventActive: currentCapture?.IsSoloTreeEventActive ?? false,
            OwnsEvent: currentCapture?.OwnsSoloTreeEvent ?? false,
            Hooks: currentCapture?.HookStatus ?? "不可用",
            CurrentBalance: currentBalance,
            BalanceBeforeSettlement: before,
            BalanceDelta: delta,
            Reward: currentController?.Reward ?? 0,
            RoundSucceeded: currentController?.RoundSucceeded ?? false,
            ReachedFinalStage: currentController?.ReachedFinalStage ?? false,
            SwingActionsSent: currentController?.SwingActionsSent ?? 0,
            TreeSwingActions: currentController?.TreeSwingActions ?? 0,
            TreesCompleted: currentController?.TreesCompleted ?? 0,
            DoubleDowns: currentController?.DoubleDowns ?? 0,
            CompletedFullRewardRounds: currentController?.CompletedFullRewardRounds ?? 0,
            ConsecutiveFullRewardRounds: currentController?.ConsecutiveFullRewardRounds ?? 0,
            FailedRounds: currentController?.FailedRounds ?? 0,
            LastSwingPosition: currentController?.LastSwingPosition,
            LastSwingQuality: currentController?.LastSwingQuality,
            RemainingHealth: currentController?.RemainingHealth,
            SecondsRemaining: currentController?.SecondsRemaining,
            PacketCount: currentCapture?.Count ?? 0,
            RecentPackets: packets);
    }
}

public sealed record SoloTreeMcpSnapshot(
    bool Available,
    bool Enabled,
    string Stage,
    string Status,
    bool EventActive,
    bool OwnsEvent,
    string Hooks,
    uint? CurrentBalance,
    int? BalanceBeforeSettlement,
    long? BalanceDelta,
    long Reward,
    bool RoundSucceeded,
    bool ReachedFinalStage,
    int SwingActionsSent,
    int TreeSwingActions,
    int TreesCompleted,
    int DoubleDowns,
    int CompletedFullRewardRounds,
    int ConsecutiveFullRewardRounds,
    int FailedRounds,
    uint? LastSwingPosition,
    int? LastSwingQuality,
    int? RemainingHealth,
    double? SecondsRemaining,
    int PacketCount,
    IReadOnlyList<SoloTreeMcpPacket> RecentPackets);

public sealed record SoloTreeMcpPacket(
    long Sequence,
    DateTimeOffset CapturedAt,
    string Direction,
    string Kind,
    byte Subtype,
    long[]? Parameters,
    ushort Opcode,
    uint DeclaredLength,
    string? RawPacketHex);
