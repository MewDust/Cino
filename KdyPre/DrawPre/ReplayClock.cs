using System.Diagnostics;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace DrawPre;

internal static unsafe class ReplayClock
{
    private static string title = "";
    public static ClockStamp Read(bool updateTitle = false)
    {
        var replay = ContentsReplayManager.StaticAddressPointers.pInstance;
        var active = replay != null && (replay->PlaybackControls & ContentsReplayPlaybackControl.InPlayback) != 0;
        if (active && updateTitle) title = replay->ReplayTitle.ToString();
        var ms = active && float.IsFinite(replay->PositionMs) ? (double?)replay->PositionMs : null;
        return new(DateTimeOffset.UtcNow, (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency),
            ms, active, active && (replay->PlaybackControls & ContentsReplayPlaybackControl.Paused) != 0,
            active ? replay->PlaybackSpeed : 1, replay == null ? 0 : replay->GameBuildRevision,
            active ? replay->Header.Timestamp : 0, active ? replay->Header.ContentFinderConditionId : (ushort)0,
            active ? title : "");
    }
}
