using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Controls;

/// <summary>
/// Horizontal fretboard, high E string on top (as in the tablature). The current notes are drawn
/// full, the next ones transparent; a thin bar shows the time left before the next event.
/// Redrawn every frame while playing (60 images/s).
/// </summary>
public sealed class FretboardControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<ExpectedNote>?> CurrentNotesProperty =
        AvaloniaProperty.Register<FretboardControl, IReadOnlyList<ExpectedNote>?>(nameof(CurrentNotes));

    public static readonly StyledProperty<IReadOnlyList<ExpectedNote>?> NextNotesProperty =
        AvaloniaProperty.Register<FretboardControl, IReadOnlyList<ExpectedNote>?>(nameof(NextNotes));

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<FretboardControl, double>(nameof(Progress));

    public static readonly StyledProperty<int> FretCountProperty =
        AvaloniaProperty.Register<FretboardControl, int>(nameof(FretCount), 15);

    public static readonly StyledProperty<SongViewModel.Feedback?> FeedbackProperty =
        AvaloniaProperty.Register<FretboardControl, SongViewModel.Feedback?>(nameof(Feedback));

    static FretboardControl()
    {
        AffectsRender<FretboardControl>(CurrentNotesProperty, NextNotesProperty, ProgressProperty, FretCountProperty, FeedbackProperty);
    }

    /// <summary>Result of the latest evaluated note, drawn over the board (lot 6 colours).</summary>
    public SongViewModel.Feedback? Feedback { get => GetValue(FeedbackProperty); set => SetValue(FeedbackProperty, value); }

    public IReadOnlyList<ExpectedNote>? CurrentNotes { get => GetValue(CurrentNotesProperty); set => SetValue(CurrentNotesProperty, value); }
    public IReadOnlyList<ExpectedNote>? NextNotes { get => GetValue(NextNotesProperty); set => SetValue(NextNotesProperty, value); }

    /// <summary>0 at the current event, 1 when the next one starts.</summary>
    public double Progress { get => GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }

    public int FretCount { get => GetValue(FretCountProperty); set => SetValue(FretCountProperty, value); }

    /// <summary>Frames drawn since the control was created (for the frame-rate display).</summary>
    public long FramesDrawn { get; private set; }

    private static readonly IBrush Wood = new SolidColorBrush(Color.Parse("#241B12"));
    private static readonly IPen FretPen = new Pen(new SolidColorBrush(Color.Parse("#6B5A45")), 2);
    private static readonly IPen NutPen = new Pen(new SolidColorBrush(Color.Parse("#D9CEBF")), 6);
    private static IBrush Inlay = Brushes.Gray;
    private static IBrush CurrentBrush = Brushes.Gray;
    private static IBrush NextBrush = Brushes.Gray;
    private static IPen NextPen = new Pen(Brushes.Gray);
    private static IBrush ProgressBrush = Brushes.Gray;
    private static IBrush CorrectBrush = Brushes.Gray;
    private static IBrush WrongBrush = Brushes.Gray;
    private static IBrush TimingBrush = Brushes.Gray;
    private static IBrush MissedBrush = Brushes.Gray;
    private static IPen PlayedPen = new Pen(Brushes.Gray);
    private static IBrush FretNumberBrush = Brushes.Gray;
    private static IBrush InkOnColour = Brushes.Gray;
    private static IPen StrikePen = new Pen(Brushes.Black, 2.5);
    private static readonly Typeface Font = new(new FontFamily("fonts:Inter#Inter"), FontStyle.Normal, FontWeight.Bold);
    private static readonly IPen[] StringPens = Enumerable.Range(0, 6)
        .Select(i => (IPen)new Pen(new SolidColorBrush(Color.Parse("#CBBBA3")), 0.8 + 0.35 * i)).ToArray();

    // Lot 18: the notes take the theme's colours (the wood and the strings stay those of a guitar).
    private static ThemePalette? brushesFor;

    // The board stays dark wood in both modes: its notes take the dark palette of the same base.
    private static void UsePalette(ThemePalette current)
    {
        if (ReferenceEquals(brushesFor, current))
            return;
        brushesFor = current;
        var p = current.IsLight ? ThemePalette.From(current.Base) : current;
        static IBrush B(Rgb c, double opacity = 1) => new SolidColorBrush(ThemeService.ToColor(c), opacity);
        Inlay = B(p.StrongBorder);
        CurrentBrush = B(p.Accent);
        NextBrush = B(p.Chip);
        NextPen = new Pen(B(p.Label), 2);
        ProgressBrush = B(p.Accent);
        CorrectBrush = B(p.RightNote);
        WrongBrush = B(p.WrongNote);
        TimingBrush = B(p.TimingNote);
        MissedBrush = B(p.MissedNote);
        PlayedPen = new Pen(B(p.WrongNote), 3);
        FretNumberBrush = B(p.Faint);
        InkOnColour = B(p.OnAccent);
        StrikePen = new Pen(B(p.Page), 2.5);
    }

    public override void Render(DrawingContext context)
    {
        UsePalette(ThemeService.Current);
        FramesDrawn++;
        var size = Bounds.Size;
        const double openWidth = 34, top = 14, bottomMargin = 26;
        double boardLeft = openWidth, boardWidth = size.Width - openWidth - 8;
        double boardHeight = size.Height - top - bottomMargin;
        if (boardWidth <= 0 || boardHeight <= 0)
            return;

        double fretWidth = boardWidth / FretCount;
        double stringGap = boardHeight / 5;
        double StringY(int guitarString) => top + (guitarString - 1) * stringGap;
        double FretX(int fret) => fret == 0 ? openWidth / 2 : boardLeft + (fret - 0.5) * fretWidth;

        context.FillRectangle(Wood, new Rect(boardLeft, top - 8, boardWidth, boardHeight + 16));

        foreach (int fret in new[] { 3, 5, 7, 9, 15, 17, 19, 21 })
            if (fret <= FretCount)
                context.DrawEllipse(Inlay, null, new Point(FretX(fret), top + boardHeight / 2), 6, 6);
        if (12 <= FretCount)
        {
            context.DrawEllipse(Inlay, null, new Point(FretX(12), top + stringGap * 1.5), 6, 6);
            context.DrawEllipse(Inlay, null, new Point(FretX(12), top + stringGap * 3.5), 6, 6);
        }

        context.DrawLine(NutPen, new Point(boardLeft, top - 8), new Point(boardLeft, top + boardHeight + 8));
        for (int fret = 1; fret <= FretCount; fret++)
        {
            double x = boardLeft + fret * fretWidth;
            context.DrawLine(FretPen, new Point(x, top - 8), new Point(x, top + boardHeight + 8));
            if (fret is 3 or 5 or 7 or 9 or 12 or 15 or 17 or 19 or 21 or 24)
                DrawText(context, fret.ToString(CultureInfo.InvariantCulture), new Point(FretX(fret), top + boardHeight + 18), 11, FretNumberBrush);
        }

        for (int s = 1; s <= 6; s++)
        {
            context.DrawLine(StringPens[s - 1], new Point(boardLeft, StringY(s)), new Point(boardLeft + boardWidth, StringY(s)));
        }

        double radius = Math.Min(13, stringGap * 0.42);
        foreach (var note in NextNotes ?? [])
            if (note.String is >= 1 and <= 6)
                context.DrawEllipse(NextBrush, NextPen, new Point(FretX(Math.Min(note.Fret, FretCount)), StringY(note.String)), radius, radius);
        foreach (var note in CurrentNotes ?? [])
        {
            if (note.String is < 1 or > 6)
                continue;
            var centre = new Point(FretX(Math.Min(note.Fret, FretCount)), StringY(note.String));
            context.DrawEllipse(CurrentBrush, null, centre, radius, radius);
            DrawText(context, note.Fret.ToString(CultureInfo.InvariantCulture), centre, 12, InkOnColour);
        }

        if (Feedback is { } feedback)
            DrawFeedback(context, feedback, FretX, StringY, radius, boardLeft + boardWidth, top + boardHeight / 2);

        double progress = Math.Clamp(Progress, 0, 1);
        context.FillRectangle(ProgressBrush, new Rect(boardLeft, size.Height - 4, boardWidth * progress, 3));
    }

    private void DrawFeedback(DrawingContext context, SongViewModel.Feedback feedback, Func<int, double> fretX,
                              Func<int, double> stringY, double radius, double boardRight, double middleY)
    {
        if (feedback.Kind == FaultKind.Extra)
        {
            // An extra note has no place on the expected grid: a red dot beside the board.
            var dot = new Point(Math.Min(Bounds.Width - 10, boardRight + 4), middleY);
            context.DrawEllipse(WrongBrush, null, dot, 7, 7);
            DrawText(context, Ui.FretboardControl_Trop, new Point(dot.X - 30, middleY - 18), 11, WrongBrush);
            return;
        }

        IBrush brush = feedback.Kind switch
        {
            FaultKind.Correct => CorrectBrush,
            FaultKind.WrongNote or FaultKind.IncompleteChord => WrongBrush,
            FaultKind.Early or FaultKind.Late => TimingBrush,
            _ => MissedBrush,
        };
        foreach (var note in feedback.Notes)
        {
            if (note.String is < 1 or > 6)
                continue;
            var centre = new Point(fretX(Math.Min(note.Fret, FretCount)), stringY(note.String));
            // Incomplete chord: the strings heard green, the missing ones red.
            var noteBrush = feedback.Kind == FaultKind.IncompleteChord
                ? (feedback.Missing.Contains(note) ? WrongBrush : CorrectBrush)
                : brush;
            context.DrawEllipse(noteBrush, null, centre, radius + 1, radius + 1);
            DrawText(context, note.Fret.ToString(CultureInfo.InvariantCulture), centre, 12, InkOnColour);
            if (feedback.Kind == FaultKind.Missed)
                context.DrawLine(StrikePen, new Point(centre.X - radius, centre.Y + radius), new Point(centre.X + radius, centre.Y - radius));
            if (feedback.Kind is FaultKind.Early or FaultKind.Late)
            {
                string arrow = feedback.Kind == FaultKind.Early ? "←" : "→";
                string text = string.Create(CultureInfo.CurrentCulture, $"{arrow} {Math.Abs(feedback.OffsetMs):0} ms");
                DrawText(context, text, new Point(centre.X + radius + 34, centre.Y), 13, TimingBrush);
            }
        }
        if (feedback.Kind == FaultKind.WrongNote && feedback.Played is { String: >= 1 and <= 6 } played)
        {
            var centre = new Point(fretX(Math.Min(played.Fret, FretCount)), stringY(played.String));
            context.DrawEllipse(null, PlayedPen, centre, radius, radius);
        }
    }

    private static void DrawText(DrawingContext context, string text, Point centre, double size, IBrush brush)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, size, brush);
        context.DrawText(formatted, new Point(centre.X - formatted.Width / 2, centre.Y - formatted.Height / 2));
    }
}
