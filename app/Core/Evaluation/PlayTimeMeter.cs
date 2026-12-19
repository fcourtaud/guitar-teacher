namespace GuitarTeacher.Core.Evaluation;

/// <summary>
/// Playing time of a session: the time the song runs, waits included (the player looks for the
/// note), pauses excluded. While the song waits and nothing was heard (no note, no attack) for
/// <see cref="IdleSeconds"/>, the count stops; it starts again with the next note heard.
/// </summary>
/// <param name="now">The clock, in seconds (any origin): the host's in the app, a fake one in tests.</param>
public sealed class PlayTimeMeter(Func<double> now)
{
    /// <summary>Silence while waiting after which the player is taken as away.</summary>
    public const double IdleSeconds = 30.0;

    private double total;
    private double counted;      // the time is counted up to here
    private bool playing;
    private bool waiting;
    private double lastHeard;    // last note or attack heard, or when play was pressed
    private double waitingSince;

    /// <summary>Seconds of playing counted since <see cref="Reset"/>, up to now.</summary>
    public double Elapsed
    {
        get
        {
            Advance(now());
            return total;
        }
    }

    /// <summary>Starts a new session from zero (the transport's state is kept).</summary>
    public void Reset()
    {
        double t = now();
        total = 0;
        counted = t;
        lastHeard = t;
        waitingSince = t;
    }

    /// <summary>The transport's state, from each position event of the engine (waiting implies playing).</summary>
    public void Update(bool isPlaying, bool isWaiting)
    {
        if (isPlaying == playing && isWaiting == waiting)
            return;
        double t = now();
        Advance(t);
        if (isPlaying && !playing)
            lastHeard = t; // pressing play is the player's doing
        if (isWaiting && !waiting)
            waitingSince = t; // each wait gets its full grace period
        playing = isPlaying;
        waiting = isWaiting;
    }

    /// <summary>A note or an attack was heard.</summary>
    public void Heard()
    {
        double t = now();
        Advance(t);
        lastHeard = t;
    }

    private void Advance(double t)
    {
        // Paused: nothing. Waiting: up to 30 s after the last sign of the player. Playing: all.
        double limit = !playing ? counted
                     : waiting ? Math.Min(t, Math.Max(lastHeard, waitingSince) + IdleSeconds)
                     : t;
        if (limit > counted)
            total += limit - counted;
        counted = Math.Max(counted, t);
    }
}
