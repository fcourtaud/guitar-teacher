namespace GuitarTeacher.Core.Import;

/// <summary>A note to place on the neck: its sounding pitch and the hints printed on the sheet.</summary>
/// <param name="Midi">Sounding pitch (already an octave below the written one).</param>
/// <param name="String">Imposed string (a circled number), 1 = high E; null when free.</param>
/// <param name="Finger">Left-hand finger written beside the note: 0 = open string, 1 to 4; null when none.</param>
/// <param name="Position">Hand position imposed from this note on (« Case 5 »: finger 1 on fret 5); null when none.</param>
public sealed record FingeringNote(int Midi, int? String = null, int? Finger = null, int? Position = null);

/// <summary>Where a note is played: string (1 = high E) and fret (0 = open, relative to the capo).</summary>
public readonly record struct Placement(int String, int Fret);

/// <summary>A note that cannot be placed, or a group of notes that cannot be played together.</summary>
public sealed class FingeringException(int group, int? note, Fingering.Reason reason) : Exception(reason.ToString())
{
    public Fingering.Reason Reason { get; } = reason;

    /// <summary>Index of the group (a beat) in the sequence given to <see cref="Fingering.Place"/>.</summary>
    public int Group { get; } = group;

    /// <summary>Index of the note in its group, when one note is at fault.</summary>
    public int? Note { get; } = note;
}

/// <summary>
/// Lot 24: strings and frets for a sequence of beats read from standard notation. Aimed at
/// beginner pieces: the left hand stays in a four-fret position (first position by default), open
/// strings are preferred, a circled string is imposed and a written finger sets the position
/// (finger n on fret position + n - 1). A dynamic programme over the beats keeps the hand still as
/// long as it can. Deterministic: the same notes always give the same tablature.
/// </summary>
public static class Fingering
{
    public const int MaxFret = 19;

    // The costs, in arbitrary units: what a beginner's teacher would choose first.
    private const double PositionCost = 1.0;   // per fret the hand is above the first position
    private const double MoveCost = 2.0;       // per fret the hand moves between two beats
    private const double FrettedCost = 0.25;   // a fretted note, against the same pitch on an open string
    private const double StretchCost = 3.0;    // five frets under four fingers
    private const double StringCost = 0.01;    // tie-break: the higher string, for a stable result

    public enum Reason { OutOfRange, WrongString, Chord }

    /// <summary>
    /// Places each group of notes (a beat: one note, or a chord) on the neck.
    /// <paramref name="openStrings"/> gives the sounding pitch of each open string, from string 1 (high)
    /// to the lowest, capo included.
    /// </summary>
    /// <exception cref="FingeringException">A note out of the neck, or a group that cannot be played.</exception>
    public static IReadOnlyList<IReadOnlyList<Placement>> Place(IReadOnlyList<IReadOnlyList<FingeringNote>> groups,
                                                               IReadOnlyList<int> openStrings)
    {
        var options = new List<List<Option>>(groups.Count);
        for (int g = 0; g < groups.Count; g++)
            options.Add(Options(groups[g], g, openStrings, useFingers: true) is { Count: > 0 } withFingers
                ? withFingers
                // Written fingers that cannot all be honoured (a misread, an unusual hint) are dropped
                // for this beat; the strings imposed stay.
                : Options(groups[g], g, openStrings, useFingers: false) is { Count: > 0 } free
                    ? free
                    : throw new FingeringException(g, null, Reason.Chord));

        // cost[g][o][p]: best total cost up to group g, with option o and hand position p (1-based).
        int positions = MaxFret + 1;
        var cost = new double[groups.Count][][];
        var from = new (int Option, int Position)[groups.Count][][];
        for (int g = 0; g < groups.Count; g++)
        {
            // The cheapest way to reach each hand position at the previous beat.
            var reach = new double[positions];
            var reachOption = new int[positions];
            if (g > 0)
                for (int pp = 1; pp < positions; pp++)
                {
                    reach[pp] = double.PositiveInfinity;
                    for (int q = 0; q < options[g - 1].Count; q++)
                        if (cost[g - 1][q][pp] < reach[pp] - 1e-9)
                            (reach[pp], reachOption[pp]) = (cost[g - 1][q][pp], q);
                }
            cost[g] = new double[options[g].Count][];
            from[g] = new (int, int)[options[g].Count][];
            for (int o = 0; o < options[g].Count; o++)
            {
                cost[g][o] = Enumerable.Repeat(double.PositiveInfinity, positions).ToArray();
                from[g][o] = new (int, int)[positions];
                var option = options[g][o];
                for (int p = 1; p < positions; p++)
                {
                    if (!option.Allows(p))
                        continue;
                    double own = option.Cost + PositionCost * (p - 1) * (option.Fretted ? 1 : 0);
                    if (g == 0)
                    {
                        cost[g][o][p] = own + MoveCost * (option.Fretted ? p - 1 : 0);
                        continue;
                    }
                    for (int pp = 1; pp < positions; pp++)
                    {
                        double before = reach[pp];
                        if (double.IsPositiveInfinity(before))
                            continue;
                        // Open strings only: the hand does not move.
                        if (!option.Fretted && p != pp)
                            continue;
                        double total = before + own + MoveCost * Math.Abs(p - pp);
                        if (total < cost[g][o][p] - 1e-9)
                        {
                            cost[g][o][p] = total;
                            from[g][o][p] = (reachOption[pp], pp);
                        }
                    }
                }
            }
        }

        // The cheapest end, then back to the start.
        int last = groups.Count - 1;
        var result = new IReadOnlyList<Placement>[groups.Count];
        if (last < 0)
            return result;
        (int bestOption, int bestPosition, double best) = (-1, -1, double.PositiveInfinity);
        for (int o = 0; o < options[last].Count; o++)
            for (int p = 1; p < positions; p++)
                if (cost[last][o][p] < best - 1e-9)
                    (bestOption, bestPosition, best) = (o, p, cost[last][o][p]);
        for (int g = last; g >= 0; g--)
        {
            result[g] = options[g][bestOption].Placements;
            (bestOption, bestPosition) = from[g][bestOption][bestPosition];
        }
        return result;
    }

    /// <summary>A way to play one group, with the hand positions it allows.</summary>
    private sealed record Option(IReadOnlyList<Placement> Placements, int MinPosition, int MaxPosition, double Cost)
    {
        public bool Fretted => MinPosition > 0;
        public bool Allows(int position) => !Fretted ? true : position >= MinPosition && position <= MaxPosition;
    }

    private static List<Option> Options(IReadOnlyList<FingeringNote> group, int index, IReadOnlyList<int> openStrings, bool useFingers)
    {
        // Each note's possible places.
        var candidates = new List<List<Placement>>();
        for (int n = 0; n < group.Count; n++)
        {
            var note = group[n];
            var places = new List<Placement>();
            for (int s = 0; s < openStrings.Count; s++)
            {
                int fret = note.Midi - openStrings[s];
                if (fret < 0 || fret > MaxFret)
                    continue;
                if (note.String is { } imposed && imposed != s + 1)
                    continue;
                if (useFingers && note.Finger is 0 && fret != 0)
                    continue;
                if (useFingers && note.Finger is > 0 && fret == 0)
                    continue;
                if (useFingers && note.Position is { } box && (fret < box || fret > box + 3))
                    continue;
                places.Add(new Placement(s + 1, fret));
            }
            if (places.Count == 0)
            {
                // With the written fingers, try again without them before giving up.
                if (useFingers)
                    return [];
                bool anywhere = Enumerable.Range(0, openStrings.Count).Any(s => note.Midi - openStrings[s] is >= 0 and <= MaxFret);
                throw new FingeringException(index, n, anywhere ? Reason.WrongString : Reason.OutOfRange);
            }
            candidates.Add(places);
        }

        var options = new List<Option>();
        var chosen = new Placement[group.Count];
        void Walk(int n)
        {
            if (n == group.Count)
            {
                if (Evaluate(chosen, group, useFingers) is { } option)
                    options.Add(option);
                return;
            }
            foreach (var place in candidates[n])
            {
                bool taken = false;
                for (int k = 0; k < n; k++)
                    taken |= chosen[k].String == place.String;
                if (taken)
                    continue;
                chosen[n] = place;
                Walk(n + 1);
            }
        }
        Walk(0);
        return options;
    }

    private static Option? Evaluate(Placement[] chosen, IReadOnlyList<FingeringNote> group, bool useFingers)
    {
        var fretted = chosen.Where(p => p.Fret > 0).Select(p => p.Fret).ToList();
        double cost = chosen.Sum(p => (p.Fret > 0 ? FrettedCost : 0) + StringCost * p.String);
        if (fretted.Count == 0)
            return new Option(chosen.ToArray(), 0, 0, cost);
        int low = fretted.Min(), high = fretted.Max();
        if (high - low > 4)
            return null;
        if (high - low == 4)
            cost += StretchCost;
        // The hand at position p covers frets p to p + 3 (p + 4 with a stretch).
        int min = Math.Max(1, high - 3), max = low;
        if (high - low == 4)
            (min, max) = (low, low);
        if (useFingers)
            for (int n = 0; n < chosen.Length; n++)
            {
                if (chosen[n].Fret == 0)
                    continue;
                if (group[n].Finger is > 0 and var finger)
                {
                    // Finger n on fret position + n - 1, or one fret lower: methods often put the
                    // little finger on fret 3 in the first position (a stretch back, not a shift).
                    int at = chosen[n].Fret - finger + 1;
                    min = Math.Max(min, Math.Max(1, at));
                    max = Math.Min(max, at + 1);
                }
                if (group[n].Position is { } box)
                    (min, max) = (Math.Max(min, box), Math.Min(max, box));
            }
        return min > max ? null : new Option(chosen.ToArray(), min, max, cost);
    }
}
