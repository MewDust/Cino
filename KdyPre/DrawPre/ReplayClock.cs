using System.Diagnostics;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace DrawPre;

internal static unsafe class ReplayClock
{
    private static string title = "";
    private static readonly object gate = new();
    private static readonly ReplayTimebase timebase = new();
    public static ClockStamp Read(bool updateTitle = false)
    {
        lock (gate)
        {
        var replay = ContentsReplayManager.StaticAddressPointers.pInstance;
        var active = replay != null && (replay->PlaybackControls & ContentsReplayPlaybackControl.InPlayback) != 0;
        if (active && updateTitle) title = replay->ReplayTitle.ToString();
        var mono = (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
        var raw = active ? replay->PositionMs : 0;
        var paused = active && (replay->PlaybackControls & ContentsReplayPlaybackControl.Paused) != 0;
        var speed = active ? replay->PlaybackSpeed : 1;
        var reading = timebase.Read(mono, active, raw, paused, speed, active ? replay->Header.Timestamp : 0);
        var main = GameMain.StaticAddressPointers.pInstance;
        var weather = WeatherManager.StaticAddressPointers.pInstance;
        uint? mapId = active && main != null && main->CurrentMapId > 0 ? main->CurrentMapId : null;
        byte? weatherId = active && weather != null ? (WeatherManager.MemberFunctionPointers.GetCurrentWeather != null ? weather->GetCurrentWeather() : weather->WeatherId) : null;
        return new(DateTimeOffset.UtcNow, mono,
            reading.ReplayMs, active, paused,
            speed, replay == null ? 0 : replay->GameBuildRevision,
            active ? replay->Header.Timestamp : 0, active ? replay->Header.ContentFinderConditionId : (ushort)0,
            active ? title : "") { EncounterMs = reading.TimeMs, RawReplayPosition = active ? raw : null,
                ReplayUnitScale = reading.Scale, TimebaseEpoch = reading.Epoch, MapId = mapId, WeatherId = weatherId };
        }
    }
}
