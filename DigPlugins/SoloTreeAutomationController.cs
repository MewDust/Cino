using System.Collections.Concurrent;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AutoTreasureHunt;

internal sealed unsafe class SoloTreeAutomationController : IDisposable
{
    private const uint SoloTreeObjectBaseId = 197371;
    private const uint SoloTreeEventId = 0x00240006;
    private const short SoloTreeScene = 14;
    private const uint SoloTreeDifficulty = 2;
    private const int MaximumSwingActions = 30;
    private int actionIntervalMilliseconds = 0;
    private TimeSpan ActionDelay => TimeSpan.FromMilliseconds(actionIntervalMilliseconds);
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(10);
    // Response-driven sends and a 7.5s scene budget were validated together.
    // Shorter 6s/7s trials with action delays missed payouts; retain a fallback.
    private const int ConservativeRoundMilliseconds = 10250;
    private int minimumSuccessfulRoundMilliseconds = 7500;
    private static readonly TimeSpan SettlementTimeout = TimeSpan.FromSeconds(30);

    private enum AutomationStage
    {
        Idle, FindAndInteract, WaitForEvent, SendEntryAction, WaitForYield21,
        SendDifficultyAction, WaitForYield23, SendSwingAction, WaitForYield24,
        SendDoubleDown, WaitForYield25,
        SendComplete, WaitForComplete, WaitForSettlement,
    }

    private readonly SoloTreePacketCapture capture;
    private readonly IObjectTable objectTable;
    private readonly IPluginLog log;
    private readonly Func<bool> hasCredential;
    // Hooks only enqueue; all transitions and sends run on the framework thread.
    private readonly ConcurrentQueue<SoloTreeCapturedPacket> observedPackets = new();
    private AutomationStage stage;
    private DateTime nextActionAt;
    private DateTime lastProgressAt;
    private int swingActionsSent;
    private int treeSwingActions;
    private int treesCompleted;
    private int doubleDowns;
    private int completedFullRewardRounds;
    private int consecutiveFullRewardRounds;
    private int failedRounds;
    private bool roundSucceeded;
    private bool reachedFinalStage;
    private DateTime eventStartedAt;
    private bool recoveryAfterComplete;
    private long reward;
    private int balanceBeforeSettlement;
    private bool balanceBeforeSettlementCaptured;
    private DateTime treeStartedAt;
    private DateTime serverTimeSampleAt;
    private int? serverSecondsRemaining;
    private uint? lastSwingPosition;
    private int? lastSwingQuality;
    private int? remainingHealth;
    private SoloTreeAim aim = new();
    private string status = "自动孤树无援未启动";
    private int enabled;
    private int? diagnosticRoundLimit;
    private readonly List<SoloTreeRoundCheck> diagnosticRounds = [];
    private int completedRounds;
    private uint? roundEntryBalance;
    private DateTimeOffset? roundStartedAt;
    private DateTimeOffset? completeSentAt;
    private DateTimeOffset? finalResultReceivedAt;
    private int settlementMinimumRoundMilliseconds;
    private int settlementActionIntervalMilliseconds;
    private int roundSwingStart;

    public SoloTreeAutomationController(
        SoloTreePacketCapture capture, IObjectTable objectTable,
        IPluginLog log, Func<bool> hasCredential)
    {
        this.capture = capture;
        this.objectTable = objectTable;
        this.log = log;
        this.hasCredential = hasCredential;
        capture.PacketObserved += OnPacketObserved;
        SoloTreeMcpDiagnostics.Attach(this, capture);
    }

    public bool Enabled => Volatile.Read(ref enabled) != 0;
    public string Status => Volatile.Read(ref status);

    internal string StageName => stage.ToString();
    internal int SwingActionsSent => swingActionsSent;
    internal int TreeSwingActions => treeSwingActions;
    internal int TreesCompleted => treesCompleted;
    internal int DoubleDowns => doubleDowns;
    internal int CompletedFullRewardRounds => completedFullRewardRounds;
    internal int ConsecutiveFullRewardRounds => consecutiveFullRewardRounds;
    internal int FailedRounds => failedRounds;
    internal bool RoundSucceeded => roundSucceeded;
    internal bool ReachedFinalStage => reachedFinalStage;
    internal long Reward => reward;
    internal int BalanceBeforeSettlement => balanceBeforeSettlement;
    internal bool HasBalanceBeforeSettlement => balanceBeforeSettlementCaptured;
    internal uint? LastSwingPosition => lastSwingPosition;
    internal int? LastSwingQuality => lastSwingQuality;
    internal int? RemainingHealth => remainingHealth;
    internal double? SecondsRemaining => serverSecondsRemaining.HasValue
        ? Math.Max(0, serverSecondsRemaining.Value - (DateTime.UtcNow - serverTimeSampleAt).TotalSeconds)
        : null;

    public void StartDiagnosticRun(int rounds)
    {
        if (rounds is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(rounds));
        if (Enabled) throw new InvalidOperationException("请先停止当前自动流程");
        SetEnabled(true);
        if (Enabled) diagnosticRoundLimit = rounds;
    }

    public string GetDiagnosticReport(int maxRounds = 10) => System.Text.Json.JsonSerializer.Serialize(new
    {
        RequestedRounds = diagnosticRoundLimit,
        Difficulty = SoloTreeDifficulty,
        ActionIntervalMilliseconds = ActionDelay.TotalMilliseconds,
        MinimumRoundSeconds = minimumSuccessfulRoundMilliseconds / 1000d,
        CompletedRounds = completedRounds,
        Enabled,
        Status,
        Rounds = diagnosticRounds.TakeLast(Math.Clamp(maxRounds, 1, 10)).ToArray(),
    });

    public void SetEnabled(bool value)
    {
        if (!value) { Stop("自动孤树无援已停止"); return; }
        // The user-facing switch always selects continuous operation, including
        // when a bounded diagnostic run is already active.
        diagnosticRoundLimit = null;
        if (Enabled) return;
        if (!hasCredential()) { status = "当前凭证不可运行自动孤树无援"; return; }
        if (!capture.IsAutomationAvailable) { status = "孤树事件收发接口不完整，未启动"; return; }
        if (capture.IsSoloTreeEventActive) { status = "请先结束当前孤树事件，再开启自动流程"; return; }

        observedPackets.Clear();
        diagnosticRounds.Clear();
        completedRounds = 0;
        swingActionsSent = 0;
        treeSwingActions = 0;
        treesCompleted = 0;
        doubleDowns = 0;
        completedFullRewardRounds = 0;
        consecutiveFullRewardRounds = 0;
        failedRounds = 0;
        balanceBeforeSettlement = 0;
        balanceBeforeSettlementCaptured = false;
        roundSucceeded = false;
        recoveryAfterComplete = false;
        reward = 0;
        ResetRoundProgress();
        lastProgressAt = DateTime.UtcNow;
        nextActionAt = lastProgressAt;
        stage = AutomationStage.FindAndInteract;
        capture.SetAutomationEnabled(true);
        Interlocked.Exchange(ref enabled, 1);
        status = "持续循环已开启，等待交互孤树无援";
    }

    public void Update()
    {
        if (!Enabled) return;
        if (!hasCredential()) { Stop("凭证已失效，自动孤树无援已停止"); return; }
        while (observedPackets.TryDequeue(out var packet))
        {
            HandlePacket(packet);
            if (!Enabled) return;
        }
        var now = DateTime.UtcNow;
        if (stage == AutomationStage.WaitForSettlement)
        {
            var balanceInventory = InventoryManager.Instance();
            if (balanceInventory != null &&
                (long)balanceInventory->GetGoldSaucerCoin() - balanceBeforeSettlement >= reward)
            {
                var settledReward = reward;
                var actualReward = (long)balanceInventory->GetGoldSaucerCoin() - balanceBeforeSettlement;
                if (reachedFinalStage) completedFullRewardRounds++;
                consecutiveFullRewardRounds = reachedFinalStage ? consecutiveFullRewardRounds + 1 : 0;
                var wasFinalStage = reachedFinalStage;
                if (RecordRoundResult(true, null)) return;
                roundSucceeded = false;
                reward = 0;
                ResetRoundProgress();
                stage = AutomationStage.FindAndInteract;
                nextActionAt = now + ActionDelay;
                lastProgressAt = now;
                status = wasFinalStage
                    ? $"已确认最终档奖励到账 {actualReward} 金碟币，连续完成 {consecutiveFullRewardRounds} 轮，继续挑战"
                    : $"已确认到账 {actualReward} 金碟币（服务器奖励 {settledReward}），继续挑战";
                return;
            }

            if (now - lastProgressAt >= SettlementTimeout)
            {
                failedRounds++;
                consecutiveFullRewardRounds = 0;
                var balance = balanceInventory == null ? "不可读" : balanceInventory->GetGoldSaucerCoin().ToString();
                log.Warning("SoloTree settlement unconfirmed: expected={Reward}, before={Before}, current={Current}",
                    reward, balanceBeforeSettlement, balance);
                if (RecordRoundResult(false, "服务器成功结果未确认到账")) return;
                minimumSuccessfulRoundMilliseconds = Math.Max(
                    minimumSuccessfulRoundMilliseconds, ConservativeRoundMilliseconds);
                if (diagnosticRoundLimit.HasValue)
                    Stop($"本轮成功结果为 {reward} 金碟币，但未确认到账（结算前 {balanceBeforeSettlement}，当前 {balance}）；已停止并保留本轮记录");
                else
                    PrepareNextRound($"本轮 {reward} 金碟币未确认到账，已恢复保守结算窗口并保留记录，继续下一轮（失败轮数 {failedRounds}）");
            }
            return;
        }
        if (stage is not (AutomationStage.FindAndInteract or AutomationStage.SendComplete) &&
            now - lastProgressAt > ResponseTimeout)
        {
            Recover($"孤树无援在 {stage} 等待超时");
            return;
        }
        if (now < nextActionAt) return;
        if (stage == AutomationStage.FindAndInteract) { TryInteractWithSoloTreeObject(); return; }
        if (stage == AutomationStage.SendComplete)
        {
            if (roundSucceeded && reward > 0)
            {
                var finishAt = eventStartedAt.AddMilliseconds(minimumSuccessfulRoundMilliseconds);
                if (now < finishAt)
                {
                    nextActionAt = finishAt;
                    status = $"服务器已确认最终档奖励 {reward} 金碟币，准备完成本轮结算";
                    return;
                }
                var inventory = InventoryManager.Instance();
                if (inventory == null) { Recover("暂时无法读取金碟币余额"); return; }
                balanceBeforeSettlement = unchecked((int)inventory->GetGoldSaucerCoin());
                balanceBeforeSettlementCaptured = true;
            }
            stage = AutomationStage.WaitForComplete;
            lastProgressAt = now;
            completeSentAt = DateTimeOffset.UtcNow;
            settlementMinimumRoundMilliseconds = minimumSuccessfulRoundMilliseconds;
            settlementActionIntervalMilliseconds = actionIntervalMilliseconds;
            if (!capture.TryCompleteSoloTreeEvent(out var error))
            {
                Recover($"结束孤树事件失败：{error}");
                return;
            }
            status = roundSucceeded && reward > 0
                ? $"结束成功事件，等待 {reward} 金碟币到账"
                : "本轮挑战失败，正在结束事件并自动重开";
            return;
        }

        var action = stage switch
        {
            AutomationStage.SendEntryAction => (Subtype: (byte)7, Parameter: (uint?)0, Next: AutomationStage.WaitForYield21),
            AutomationStage.SendDifficultyAction => (Subtype: (byte)9, Parameter: (uint?)SoloTreeDifficulty, Next: AutomationStage.WaitForYield23),
            AutomationStage.SendSwingAction => (Subtype: (byte)10, Parameter: (uint?)aim.Position, Next: AutomationStage.WaitForYield24),
            AutomationStage.SendDoubleDown => (Subtype: (byte)11, Parameter: (uint?)null, Next: AutomationStage.WaitForYield25),
            _ => default,
        };
        if (action.Subtype == 0) return;
        if (action.Subtype == 10 && treeSwingActions >= MaximumSwingActions)
        {
            roundSucceeded = false;
            reward = 0;
            QueueAction(AutomationStage.SendComplete, "当前树超过挥砍保护上限，结束本轮后自动重开");
            return;
        }
        // Set the expected response before sending; a response can arrive immediately.
        stage = action.Next;
        lastProgressAt = now;
        if (!capture.TrySendEventAction(SoloTreeEventId, SoloTreeScene, action.Subtype, action.Parameter, out var sendError))
        {
            Recover(sendError);
            return;
        }
        if (action.Subtype == 10) { swingActionsSent++; treeSwingActions++; lastSwingPosition = action.Parameter; }
        if (action.Subtype == 11) doubleDowns++;
        status = action.Subtype switch
        {
            7 => "已提交开始动作，等待服务器初始化",
            9 => $"已提交难度选项 {SoloTreeDifficulty}，等待挥砍就绪",
            11 => $"已提交第 {doubleDowns} 次翻倍，等待下一棵树",
            _ => $"已提交第 {swingActionsSent} 次挥砍，等待服务器结果",
        };
    }

    public void Dispose()
    {
        Stop("自动孤树无援已停止");
        capture.PacketObserved -= OnPacketObserved;
        SoloTreeMcpDiagnostics.Detach(this);
    }

    private void OnPacketObserved(SoloTreeCapturedPacket packet)
    {
        if (Enabled && packet.EventId == SoloTreeEventId && packet.Scene == SoloTreeScene &&
            (packet.Direction == "ServerToClient" || packet.Kind.StartsWith("EventComplete/", StringComparison.Ordinal)))
            observedPackets.Enqueue(packet);
    }

    private void HandlePacket(SoloTreeCapturedPacket packet)
    {
        switch (packet.Kind)
        {
            case "EventPlay" when stage == AutomationStage.WaitForEvent:
                eventStartedAt = packet.CapturedAt.UtcDateTime;
                QueueAction(AutomationStage.SendEntryAction, "已进入孤树事件，准备提交开始动作");
                break;
            case "EventYield/21" when stage == AutomationStage.WaitForYield21:
                QueueAction(AutomationStage.SendDifficultyAction, "服务器已初始化，准备选择难度");
                break;
            case "EventYield/23" when stage == AutomationStage.WaitForYield23:
                if (packet.Parameters is not { Length: >= 9 } ready || ready[0] != 1 || ready[2] <= 0)
                {
                    Recover("孤树挥砍就绪数据无效");
                    return;
                }
                treeStartedAt = DateTime.UtcNow;
                remainingHealth = (int)ready[2];
                QueueAction(AutomationStage.SendSwingAction, "服务器允许挥砍，准备提交动作");
                break;
            case "EventYield/24" when stage == AutomationStage.WaitForYield24:
                HandleSwingResult(packet);
                break;
            case "EventYield/25" when stage == AutomationStage.WaitForYield25:
                if (packet.Parameters is not { Length: >= 7 } next || next[0] != 1 || next[1] <= 0)
                {
                    Recover("翻倍后的树状态无效");
                    return;
                }
                aim = new SoloTreeAim();
                treeSwingActions = 0;
                roundSucceeded = false;
                reachedFinalStage = false;
                remainingHealth = (int)next[1];
                lastSwingPosition = null;
                lastSwingQuality = null;
                treeStartedAt = DateTime.UtcNow;
                // Yield 25 carries the remaining game time in seconds in [6].
                serverSecondsRemaining = next[6] is >= 0 and <= 120 ? (int)next[6] : null;
                serverTimeSampleAt = treeStartedAt;
                QueueAction(AutomationStage.SendSwingAction, $"翻倍已开始，下一棵树剩余 {next[1]}，准备挥砍");
                break;
            default:
                if (packet.Kind.StartsWith("EventComplete/", StringComparison.Ordinal))
                {
                    if (stage != AutomationStage.WaitForComplete)
                        break;
                    if (recoveryAfterComplete)
                    {
                        recoveryAfterComplete = false;
                        if (RecordRoundResult(false, status)) break;
                        PrepareNextRound($"已恢复事件状态，准备重新挑战（失败轮数 {failedRounds}）");
                    }
                    else if (roundSucceeded && reward > 0)
                    {
                        QueueAction(AutomationStage.WaitForSettlement, $"结算包已发送，等待 {reward} 金碟币实际到账");
                    }
                    else
                    {
                        failedRounds++;
                        consecutiveFullRewardRounds = 0;
                        if (RecordRoundResult(false, "本轮挥砍或翻倍失败")) break;
                        PrepareNextRound($"本轮挑战失败，自动继续（失败轮数 {failedRounds}）");
                    }
                }
                break;
        }
    }

    private void HandleSwingResult(SoloTreeCapturedPacket packet)
    {
        if (packet.Parameters is not { Length: >= 9 } result || result[0] != 1 ||
            result[1] is < 0 or > 3 || result[2] < 0)
        {
            Recover("服务器未接受当前孤树动作");
            return;
        }
        lastSwingQuality = (int)result[1];
        remainingHealth = (int)result[2];
        // [1] is hit quality, [2] remaining health, [5] completion.
        // Weak hits can finish a tree; critical hits need not finish it.
        if (result[5] == 1)
        {
            roundSucceeded = result[2] == 0;
            reward = roundSucceeded ? result[7] : 0;
            reachedFinalStage = roundSucceeded && result[8] == 0;
            if (reachedFinalStage) finalResultReceivedAt = packet.CapturedAt;
            if (roundSucceeded)
                treesCompleted++;
            // The last field carries the next stake; [6] changes across bonus
            // rounds and is not a reliable permission flag for double-down.
            if (roundSucceeded && result[8] > 0)
            {
                QueueAction(AutomationStage.SendDoubleDown, $"第 {treesCompleted} 棵树已砍倒，准备翻倍继续");
                return;
            }
            QueueAction(AutomationStage.SendComplete, roundSucceeded
                ? $"服务器确认最终档奖励 {reward} 金碟币，准备结算本轮"
                : "服务器报告本轮结束，准备退出事件");
            return;
        }
        if (result[2] <= 0)
        {
            Recover("服务器状态已结束但未确认成功");
            return;
        }
        aim.Observe((int)result[1], (int)result[2]);
        QueueAction(AutomationStage.SendSwingAction, $"挥砍评价 {result[1]}，剩余 {result[2]}，调整下一次位置为 {aim.Position}");
    }

    private void QueueAction(AutomationStage nextStage, string message)
    {
        stage = nextStage;
        lastProgressAt = DateTime.UtcNow;
        nextActionAt = lastProgressAt + ActionDelay;
        status = message;
    }

    private void Stop(string message)
    {
        if (capture.OwnsSoloTreeEvent && !capture.TryCompleteSoloTreeEvent(out var error))
            log.Warning("Failed to close automated SoloTree event: {Error}", error);
        Interlocked.Exchange(ref enabled, 0);
        capture.SetAutomationEnabled(false);
        observedPackets.Clear();
        stage = AutomationStage.Idle;
        status = message;
    }

    private void Recover(string message)
    {
        observedPackets.Clear();
        if (capture.OwnsSoloTreeEvent && capture.IsSoloTreeEventActive)
        {
            recoveryAfterComplete = true;
            roundSucceeded = false;
            reward = 0;
            stage = AutomationStage.WaitForComplete;
            lastProgressAt = DateTime.UtcNow;
            nextActionAt = lastProgressAt;
            status = $"{message}，正在关闭本轮并自动恢复";
            if (!capture.TryCompleteSoloTreeEvent(out var closeError))
                status = $"{message}；暂时无法结束事件，将重试恢复：{closeError}";
            return;
        }

        recoveryAfterComplete = false;
        PrepareNextRound($"{message}，稍后自动重试");
    }

    private void PrepareNextRound(string message)
    {
        roundSucceeded = false;
        reward = 0;
        ResetRoundProgress();
        stage = AutomationStage.FindAndInteract;
        lastProgressAt = DateTime.UtcNow;
        nextActionAt = lastProgressAt + TimeSpan.FromSeconds(2);
        status = message;
    }

    private void ResetRoundProgress()
    {
        treeSwingActions = 0;
        treesCompleted = 0;
        doubleDowns = 0;
        aim = new SoloTreeAim();
        serverSecondsRemaining = null;
        lastSwingPosition = null;
        lastSwingQuality = null;
        remainingHealth = null;
        reachedFinalStage = false;
    }

    private bool RecordRoundResult(bool confirmed, string? failure)
    {
        var inventory = InventoryManager.Instance();
        uint? balance = inventory == null ? null : inventory->GetGoldSaucerCoin();
        var checkedAt = DateTimeOffset.UtcNow;
        diagnosticRounds.Add(new SoloTreeRoundCheck(
            ++completedRounds, checkedAt, roundEntryBalance,
            balanceBeforeSettlementCaptured ? balanceBeforeSettlement : null,
            balance, reward, confirmed, treesCompleted, failure,
            roundStartedAt, completeSentAt,
            roundStartedAt.HasValue ? (checkedAt - roundStartedAt.Value).TotalSeconds : null,
            swingActionsSent - roundSwingStart, reachedFinalStage,
            balanceBeforeSettlementCaptured && balance.HasValue
                ? (long)balance.Value - balanceBeforeSettlement : null,
            eventStartedAt == default ? null : new DateTimeOffset(eventStartedAt),
            finalResultReceivedAt, settlementMinimumRoundMilliseconds, settlementActionIntervalMilliseconds));
        if (diagnosticRounds.Count > 64) diagnosticRounds.RemoveAt(0);
        if (!diagnosticRoundLimit.HasValue || completedRounds < diagnosticRoundLimit.Value) return false;
        Stop($"已完成 {completedRounds} 轮检查，确认到账 {diagnosticRounds.Count(item => item.RewardConfirmed)} 轮，自动流程已停止");
        return true;
    }

    private void TryInteractWithSoloTreeObject()
    {
        var target = objectTable.FirstOrDefault(gameObject =>
            gameObject.BaseId == SoloTreeObjectBaseId && gameObject.EntityId != 0 && gameObject.Address != nint.Zero);
        if (target is null) { status = "请靠近孤树无援设施后开启自动流程"; return; }
        var targetSystem = TargetSystem.Instance();
        if (targetSystem == null) { Recover("当前无法取得游戏交互系统"); return; }
        var inventory = InventoryManager.Instance();
        roundEntryBalance = inventory == null ? null : inventory->GetGoldSaucerCoin();
        roundStartedAt = DateTimeOffset.UtcNow;
        completeSentAt = null;
        finalResultReceivedAt = null;
        roundSwingStart = swingActionsSent;
        balanceBeforeSettlementCaptured = false;
        stage = AutomationStage.WaitForEvent;
        lastProgressAt = DateTime.UtcNow;
        targetSystem->InteractWithObject((GameObject*)target.Address, true);
        status = "已交互孤树无援，等待服务器事件";
    }
}

internal sealed record SoloTreeRoundCheck(
    int Round, DateTimeOffset CheckedAt, uint? EntryBalance, int? BalanceBeforeSettlement,
    uint? BalanceAfterSettlement, long ExpectedReward, bool RewardConfirmed,
    int TreesCompleted, string? Failure,
    DateTimeOffset? StartedAt, DateTimeOffset? CompleteSentAt,
    double? DurationSeconds, int SwingActions, bool ReachedFinalStage, long? ActualReward,
    DateTimeOffset? EventStartedAt, DateTimeOffset? FinalResultReceivedAt,
    int MinimumRoundMilliseconds, int ActionIntervalMilliseconds);
