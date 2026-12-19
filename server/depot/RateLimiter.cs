namespace GuitarTeacher.Depot;

/// <summary>At most N uploads per contributor over a sliding hour (in memory: a restart forgets).</summary>
public sealed class RateLimiter(int perHour, TimeProvider clock)
{
    private readonly Dictionary<string, Queue<DateTimeOffset>> recent = [];
    private readonly Lock gate = new();

    public bool TryTake(string contributor)
    {
        var now = clock.GetUtcNow();
        lock (gate)
        {
            if (!recent.TryGetValue(contributor, out var times))
                recent[contributor] = times = new Queue<DateTimeOffset>();
            while (times.Count > 0 && now - times.Peek() >= TimeSpan.FromHours(1))
                times.Dequeue();
            if (times.Count >= perHour)
                return false;
            times.Enqueue(now);
            return true;
        }
    }
}
