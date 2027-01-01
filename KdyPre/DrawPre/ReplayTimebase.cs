using System;

namespace DrawPre;

// The SDK field name alone is not a unit guarantee. Calibrate against elapsed
// playback time, retain the raw reading, and use a continuous clock while learning.
internal sealed class ReplayTimebase
{
    public readonly record struct Reading(double TimeMs, double? ReplayMs, double? Scale, int Epoch);
    private bool initialized, wasActive;
    private long lastWall;
    private double lastRaw, time, expectedSpan, rawSpan;
    private float lastSpeed = 1;
    private bool wasPaused;
    private uint recording;
    private double? scale, candidate;
    private int confirmations, epoch;

    public Reading Read(long wallMs, bool active, double raw, bool paused, float speed, uint identity)
    {
        active &= double.IsFinite(raw) && raw >= 0;
        speed = float.IsFinite(speed) && speed > 0 && speed <= 100 ? speed : 1;
        if (initialized && wallMs < lastWall) return Result(active, raw);
        if (!initialized)
        {
            initialized = true; time = wallMs;
        }
        else
        {
            var wallDelta = wallMs - lastWall;
            var expected = wasActive ? (wasPaused ? 0 : wallDelta * (double)lastSpeed) : wallDelta;
            var changed = active != wasActive || (active && identity != recording);
            var delta = raw - lastRaw;
            var continuous = active && wasActive && !changed;
            var stable = continuous && paused == wasPaused && speed == lastSpeed;
            var seek = continuous && (scale.HasValue
                ? delta * scale.Value < -250 || Math.Abs(delta * scale.Value - expected) > Math.Max(2000, expected * 4 + 250)
                : delta < -.02);
            if (changed || seek)
            {
                epoch++;
                expectedSpan = rawSpan = 0; confirmations = 0; candidate = null;
                if (changed) scale = null;
            }
            if (stable && !seek && !paused && wallDelta > 0)
            {
                expectedSpan += expected; rawSpan += Math.Max(0, delta);
                if (expectedSpan >= 200 && !scale.HasValue)
                {
                    var ratio = rawSpan / expectedSpan;
                    double? observed = ratio is >= .0006 and <= .0014 ? 1000
                        : ratio is >= .6 and <= 1.4 ? 1 : null;
                    confirmations = observed.HasValue && observed == candidate ? confirmations + 1 : 1;
                    candidate = observed;
                    if (observed.HasValue && confirmations >= 3) scale = observed;
                    expectedSpan = rawSpan = 0;
                }
            }
            else { expectedSpan = rawSpan = 0; }
            // Learning a scale never changes the origin of the logical clock.
            // Pauses and speed changes are accounted for before calibration too.
            time += continuous && !seek && scale.HasValue ? Math.Max(0, delta * scale.Value) : expected;
        }
        lastWall = wallMs; lastRaw = raw; wasActive = active; wasPaused = paused;
        lastSpeed = speed; recording = identity;
        return Result(active, raw);
    }

    private Reading Result(bool active, double raw) => new(time,
        active && scale.HasValue ? raw * scale.Value : null, scale, epoch);
}
