using System.Collections.Concurrent;

namespace DrawPre;

// Native callbacks only copy data here. Catalog access, object-table reads and disk I/O run elsewhere.
public sealed class CaptureIngress(int capacity = 32768)
{
    private readonly ConcurrentQueue<RawObservation> queue = new();
    private int pending;
    private long sessionId;
    private long dropped;
    public long SessionId => Interlocked.Read(ref sessionId);
    public long Dropped => Interlocked.Read(ref dropped);
    public int Pending => Volatile.Read(ref pending);

    public void Activate(long id) => Interlocked.Exchange(ref sessionId, id);
    public void Add(RawObservation observation)
    {
        if (observation.SessionId == 0 || observation.SessionId != SessionId) return;
        if (Interlocked.Increment(ref pending) > capacity)
        {
            Interlocked.Decrement(ref pending);
            Interlocked.Increment(ref dropped);
            return;
        }
        queue.Enqueue(observation);
    }

    public bool TryRead(out RawObservation observation)
    {
        if (!queue.TryDequeue(out observation!)) return false;
        Interlocked.Decrement(ref pending);
        return true;
    }
}
