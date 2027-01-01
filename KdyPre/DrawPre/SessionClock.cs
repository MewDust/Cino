namespace DrawPre;

// Separate replay segments prevent a seek/restart from looking like one continuous encounter.
public sealed class SessionClock(ClockStamp start)
{
    private double? lastReplay;
    private uint? recording;
    private long lastObservationMs = long.MinValue;
    public int Segment { get; private set; } = 1;
    public double Elapsed(ClockStamp stamp) => Math.Max(0, stamp.MonotonicMs - start.MonotonicMs);
    public string? Observe(ClockStamp stamp)
    {
        // A callback accepted before a frame snapshot may be processed after it.
        // Its older clock observation is not a seek.
        if (stamp.MonotonicMs < lastObservationMs) return null;
        lastObservationMs = stamp.MonotonicMs;
        string? reason = null;
        if (stamp.InReplay)
        {
            if (recording.HasValue && recording != stamp.RecordingTimestamp) reason = "录像标识改变";
            else if (lastReplay.HasValue && stamp.ReplayMs < lastReplay - 250) reason = "回放时钟回跳";
            recording = stamp.RecordingTimestamp;
            lastReplay = stamp.ReplayMs;
        }
        if (reason != null) Segment++;
        return reason;
    }
}
