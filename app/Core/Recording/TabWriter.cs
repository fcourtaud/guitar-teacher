using System.Globalization;
using System.Text;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Recording;

/// <summary>A note heard in a recording, placed on the song's beats (quarter notes from the first bar line).</summary>
public sealed record HeardNote(double Beat, double LengthBeats, int Midi);

public sealed record TabWriterOptions
{
    public string Title { get; init; } = "Enregistrement";
    /// <summary>Quarter notes per minute.</summary>
    public double Tempo { get; init; } = 80;
    public int BeatsPerBar { get; init; } = 4;
    public int BeatUnit { get; init; } = 4;
    /// <summary>Rhythm grid: 4 snaps to sixteenth notes, 2 to eighth notes.</summary>
    public int StepsPerQuarter { get; init; } = 4;
}

/// <summary>The written tablature, and what was changed to write it.</summary>
public sealed record TabDraft(string AlphaTex, int EventCount, int BarCount, int TransposedNotes, int DroppedNotes);

/// <summary>
/// Lot 11: writes what was played as a tablature to correct by hand. The rhythm is snapped to a grid,
/// notes struck together become a chord, and each note gets a string and a fret close to the
/// previous ones (standard tuning). A draft: the player knows best where they played.
/// </summary>
public static class TabWriter
{
    public const int LowestMidi = 40, HighestMidi = 88;

    // Note values in sixteenths, longest first: (length, alphaTex duration, dotted).
    private static readonly (int Sixteenths, int Duration, bool Dotted)[] Values =
        [(16, 1, false), (12, 2, true), (8, 2, false), (6, 4, true), (4, 4, false), (3, 8, true), (2, 8, false), (1, 16, false)];

    public static TabDraft Write(IReadOnlyList<HeardNote> notes, TabWriterOptions options)
    {
        int spq = options.StepsPerQuarter is 1 or 2 or 4 ? options.StepsPerQuarter : 4;
        int sixteenthsPerStep = 4 / spq;
        int barSixteenths = options.BeatsPerBar * 16 / options.BeatUnit;
        if (barSixteenths < 1 || options.BeatsPerBar * 16 % options.BeatUnit != 0)
            throw new ArgumentException(CoreText.TabWriter_MesureNonPriseCharge, nameof(options));

        // 1. Snap to the grid; notes on the same step are struck together.
        int transposed = 0, dropped = 0;
        var groups = new SortedDictionary<int, (List<int> Midi, int Length)>();
        foreach (var n in notes)
        {
            int step = (int)Math.Round(n.Beat * spq, MidpointRounding.AwayFromZero);
            if (step < 0)
            {
                dropped++;
                continue;
            }
            int midi = n.Midi;
            while (midi < LowestMidi) midi += 12;
            while (midi > HighestMidi) midi -= 12;
            if (midi != n.Midi)
                transposed++;
            int length = Math.Max(1, (int)Math.Round(n.LengthBeats * spq, MidpointRounding.AwayFromZero));
            if (!groups.TryGetValue(step, out var g))
                groups[step] = g = ([], 0);
            if (!g.Midi.Contains(midi))
                g.Midi.Add(midi);
            groups[step] = (g.Midi, Math.Max(g.Length, length));
        }

        // 2. Each attack lasts until the next one, or less when it stopped sounding before.
        var items = new List<Item>();
        var steps = groups.Keys.ToList();
        var fingering = Fingering.Choose(steps.Select(s => (IReadOnlyList<int>)groups[s].Midi).ToList(), ref dropped);
        int cursor = 0;
        for (int i = 0; i < steps.Count; i++)
        {
            int step = steps[i];
            var (_, length) = groups[step];
            if (step > cursor)
                items.Add(new Item(cursor * sixteenthsPerStep, (step - cursor) * sixteenthsPerStep, null));
            int gap = i + 1 < steps.Count ? steps[i + 1] - step : length;
            int sounding = Math.Min(length, gap);
            // A note let go just before the next one is played legato: no tiny rest in between.
            if (gap - sounding <= Math.Max(1, gap / 4))
                sounding = gap;
            var positions = fingering[i];
            if (positions.Count == 0)
            {
                cursor = step;
                continue;
            }
            items.Add(new Item(step * sixteenthsPerStep, sounding * sixteenthsPerStep, positions));
            cursor = step + sounding;
        }
        int end = cursor * sixteenthsPerStep;
        int barCount = Math.Max(1, (end + barSixteenths - 1) / barSixteenths);
        if (end < barCount * barSixteenths)
            items.Add(new Item(end, barCount * barSixteenths - end, null));

        // 3. Write the bars: each item cut at the bar lines and into note values. A long note goes
        //    on over the bar line tied (not struck again); within a bar, what a single value cannot
        //    hold becomes a rest: only the attacks matter for playing, and the text stays readable.
        var bars = Enumerable.Range(0, barCount).Select(_ => new List<string>()).ToList();
        int currentDuration = 0;
        int events = 0;
        foreach (var item in items)
        {
            int at = item.Start, left = item.Length;
            bool first = true, sounding = true;
            while (left > 0)
            {
                int bar = at / barSixteenths;
                int roomInBar = (bar + 1) * barSixteenths - at;
                var value = Values.First(v => v.Sixteenths <= Math.Min(left, roomInBar));
                string token;
                if (item.Positions is null)
                    token = "r";
                else if (first)
                    token = Chord(item.Positions, tied: false);
                else if (sounding && at % barSixteenths == 0 && left >= 4)
                    token = Chord(item.Positions, tied: true);
                else
                {
                    token = "r";
                    sounding = false;
                }
                if (value.Dotted)
                    token += "{d}";
                if (value.Duration != currentDuration)
                {
                    token = $":{value.Duration} {token}";
                    currentDuration = value.Duration;
                }
                if (item.Positions is not null && first)
                    events++;
                bars[Math.Min(bar, barCount - 1)].Add(token);
                at += value.Sixteenths;
                left -= value.Sixteenths;
                first = false;
            }
        }

        var text = new StringBuilder();
        text.Append("\\title \"").Append(options.Title.Replace("\"", "'", StringComparison.Ordinal)).Append("\"\n");
        text.Append("\\tempo ").Append(Math.Round(options.Tempo).ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("\\ts ").Append(options.BeatsPerBar).Append(' ').Append(options.BeatUnit).Append('\n');
        text.Append(".\n");
        for (int b = 0; b < bars.Count; b++)
        {
            text.Append(string.Join(' ', bars[b]));
            text.Append(b + 1 < bars.Count ? " |\n" : "\n");
        }
        return new TabDraft(text.ToString(), events, barCount, transposed, dropped);
    }

    private sealed record Item(int Start, int Length, IReadOnlyList<(int Fret, int String)>? Positions);

    private static string Chord(IReadOnlyList<(int Fret, int String)> positions, bool tied)
    {
        var parts = positions.Select(p => tied ? $"-.{p.String}" : $"{p.Fret}.{p.String}").ToList();
        return parts.Count == 1 ? parts[0] : $"({string.Join(' ', parts)})";
    }
}
