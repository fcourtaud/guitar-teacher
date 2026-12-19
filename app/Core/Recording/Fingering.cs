namespace GuitarTeacher.Core.Recording;

/// <summary>
/// Chooses a string and a fret for every note of a phrase (standard tuning), as a hand would: it
/// sits at a position covering four frets, open strings are free, and moving the hand costs more
/// than a slightly higher position. The whole phrase is weighed at once (dynamic programming over
/// the hand position), so a riff stays in one position instead of drifting note by note.
/// </summary>
public static class Fingering
{
    // Standard tuning, string 1 (high E) to string 6 (low E).
    private static readonly int[] OpenStrings = [0, 64, 59, 55, 50, 45, 40];
    private const int MaxFret = 22;
    private const int HighestPosition = 19; // the hand's first fret: covers 19 to 22
    private const int Reach = 3;            // frets above the position without stretching

    /// <summary>One list of (fret, string) per attack, by string. Notes that cannot be placed (more notes than strings) are dropped, highest first.</summary>
    public static List<IReadOnlyList<(int Fret, int String)>> Choose(IReadOnlyList<IReadOnlyList<int>> attacks, ref int dropped)
    {
        // Every way to play each attack, with its own cost.
        var candidates = new List<List<Candidate>>();
        foreach (var midi in attacks)
            candidates.Add(Candidates(midi, ref dropped));

        int n = attacks.Count;
        const int positions = HighestPosition + 1; // index 1..19
        var cost = new double[positions];
        for (int p = 1; p < positions; p++)
            cost[p] = 0.05 * p;
        var chosen = new int[n][];   // per attack and hand position: the candidate played
        var came = new int[n][];     // per attack and hand position: the previous hand position
        for (int i = 0; i < n; i++)
        {
            chosen[i] = new int[positions];
            came[i] = new int[positions];
            // Cheapest way to arrive at each position from the previous attack.
            var arrive = new double[positions];
            for (int p = 1; p < positions; p++)
            {
                arrive[p] = double.MaxValue;
                for (int q = 1; q < positions; q++)
                {
                    double c = cost[q] + (p == q ? 0.0 : 2.0 + 0.5 * Math.Abs(p - q));
                    if (c < arrive[p])
                    {
                        arrive[p] = c;
                        came[i][p] = q;
                    }
                }
            }
            var next = new double[positions];
            for (int p = 1; p < positions; p++)
            {
                next[p] = double.MaxValue;
                chosen[i][p] = -1;
                for (int k = 0; k < candidates[i].Count; k++)
                {
                    double c = candidates[i][k].CostAt(p);
                    if (c < double.MaxValue && arrive[p] + c + 0.05 * p < next[p])
                    {
                        next[p] = arrive[p] + c + 0.05 * p;
                        chosen[i][p] = k;
                    }
                }
            }
            cost = next;
        }

        // Back from the cheapest last position.
        var result = new List<IReadOnlyList<(int Fret, int String)>>(new IReadOnlyList<(int, int)>[n]);
        int at = 1;
        for (int p = 2; p < positions; p++)
            if (cost[p] < cost[at])
                at = p;
        for (int i = n - 1; i >= 0; i--)
        {
            int k = chosen[i][at];
            result[i] = k >= 0 ? candidates[i][k].Notes : [];
            at = came[i][at];
        }
        return result;
    }

    private sealed record Candidate(IReadOnlyList<(int Fret, int String)> Notes, double ShapeCost)
    {
        /// <summary>Cost of playing it with the hand at this position (out of reach is possible, but dear).</summary>
        public double CostAt(int position)
        {
            double c = ShapeCost;
            foreach (var (fret, _) in Notes)
            {
                if (fret == 0)
                    continue;
                if (fret < position)
                    c += 10.0 * (position - fret);
                else if (fret > position + Reach + 1)
                    c += 10.0 * (fret - position - Reach);
                else if (fret == position + Reach + 1)
                    c += 1.5; // a stretch
            }
            return c;
        }
    }

    private static List<Candidate> Candidates(IReadOnlyList<int> midiNotes, ref int dropped)
    {
        var notes = midiNotes.OrderBy(m => m).ToList();
        while (notes.Count > 0)
        {
            var found = new List<Candidate>();
            var current = new List<(int Fret, int String)>();
            var used = new bool[7];

            void Search(int index)
            {
                if (index == notes.Count)
                {
                    var shape = current.OrderBy(p => p.String).ToList();
                    found.Add(new Candidate(shape, ShapeCost(shape)));
                    return;
                }
                for (int s = 1; s <= 6; s++)
                {
                    int fret = notes[index] - OpenStrings[s];
                    if (used[s] || fret < 0 || fret > MaxFret)
                        continue;
                    used[s] = true;
                    current.Add((fret, s));
                    Search(index + 1);
                    current.RemoveAt(current.Count - 1);
                    used[s] = false;
                }
            }

            Search(0);
            if (found.Count > 0)
                return found;
            notes.RemoveAt(notes.Count - 1);
            dropped++;
        }
        return [new Candidate([], 0.0)];
    }

    // A chord on neighbouring strings is easier to strum than one with skipped strings.
    private static double ShapeCost(List<(int Fret, int String)> shape)
    {
        if (shape.Count < 2)
            return 0.0;
        int lowest = shape.Min(p => p.String), highest = shape.Max(p => p.String);
        return 2.0 * (highest - lowest + 1 - shape.Count);
    }
}
