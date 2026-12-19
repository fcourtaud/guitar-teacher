using AlphaTab.Rendering.Utils;
using Avalonia;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.App.Services;

/// <summary>
/// Places the playing cursor on the rendered tablature from alphaTab's beat positions, gliding
/// between two beats of the same line, and finds the beat under a click.
/// </summary>
public sealed class TabCursor
{
    private readonly RenderedScore rendered;
    private readonly Dictionary<double, BeatBounds> beats = [];
    private readonly Dictionary<double, List<BeatBounds>> allStaves = [];

    public TabCursor(RenderedScore rendered)
    {
        this.rendered = rendered;
        foreach (var system in rendered.Bounds?.StaffSystems ?? [])
            foreach (var masterBar in system.Bars)
                foreach (var bar in masterBar.Bars)
                    foreach (var beat in bar.Beats)
                    {
                        beats.TryAdd(beat.Beat.Id, beat);
                        if (!allStaves.TryGetValue(beat.Beat.Id, out var list))
                            allStaves[beat.Beat.Id] = list = [];
                        list.Add(beat);
                    }
    }

    /// <summary>Cursor rectangle (device-independent pixels) at <paramref name="fraction"/> of the way to the next event.</summary>
    public Rect? CursorRect(ExpectedEvent current, ExpectedEvent? next, double fraction)
    {
        if (!beats.TryGetValue(current.BeatId, out var beat))
            return null;
        var line = beat.BarBounds.MasterBarBounds;
        double x = beat.OnNotesX;
        double targetX = line.VisualBounds.X + line.VisualBounds.W; // end of the bar by default
        if (next is not null && beats.TryGetValue(next.BeatId, out var nextBeat)
            && nextBeat.BarBounds.MasterBarBounds.StaffSystemBounds == line.StaffSystemBounds
            && nextBeat.OnNotesX > x)
        {
            targetX = nextBeat.OnNotesX;
        }
        x += (targetX - x) * Math.Clamp(fraction, 0, 1);

        var height = line.LineAlignedBounds;
        double s = rendered.Scale;
        return new Rect(x / s - 1.5, height.Y / s, 3, height.H / s);
    }

    /// <summary>Point under the beat of an expected event, below its line (device-independent pixels).</summary>
    public Point? MarkerPoint(ExpectedEvent expected)
    {
        if (!beats.TryGetValue(expected.BeatId, out var beat))
            return null;
        var line = beat.BarBounds.MasterBarBounds.LineAlignedBounds;
        double s = rendered.Scale;
        return new Point(beat.OnNotesX / s, (line.Y + line.H) / s + 6);
    }

    /// <summary>
    /// Where each note of an expected event is drawn (device-independent pixels): its head on the
    /// standard staff, its fret number on the tablature. Strings numbered as guitarists do (1 = high E).
    /// </summary>
    public IEnumerable<NoteMark> NoteMarks(ExpectedEvent expected)
    {
        if (!allStaves.TryGetValue(expected.BeatId, out var staves))
            yield break;
        double s = rendered.Scale;
        foreach (var beat in staves)
        {
            var bars = beat.BarBounds.MasterBarBounds.Bars;
            bool tab = bars.Count > 0 && ReferenceEquals(bars[bars.Count - 1], beat.BarBounds);
            foreach (var note in beat.Notes ?? [])
            {
                int strings = note.Note.Beat.Voice.Bar.Staff.Tuning.Count;
                var head = note.NoteHeadBounds;
                yield return new NoteMark(strings - (int)note.Note.String + 1, new Rect(head.X / s, head.Y / s, head.W / s, head.H / s), tab);
            }
        }
    }

    /// <summary>alphaTab beat id under a point of the tablature (device-independent pixels), if any.</summary>
    public double? BeatIdAt(Point point) =>
        rendered.Bounds?.GetBeatAtPos(point.X * rendered.Scale, point.Y * rendered.Scale)?.Id;
}

/// <summary>A note of the rendered score: its string (1 = high E), its box, on the tablature or the standard staff.</summary>
public readonly record struct NoteMark(int String, Rect Box, bool OnTab);
