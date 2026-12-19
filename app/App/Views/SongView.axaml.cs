using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using GuitarTeacher.Core.Evaluation;
using Avalonia.Threading;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.App.Views;

public partial class SongView : UserControl
{
    private readonly DispatcherTimer resizeDebounce;
    private TabCursor? cursor;
    private bool animating;
    private long fpsFrames;
    private DateTime fpsWindowStart = DateTime.UtcNow;
    private (int Index, bool Waiting) awaitedDrawn = (-2, false);

    public SongView()
    {
        InitializeComponent();
        // Re-render after the size settles: alphaTab lays the bars out for the available width.
        resizeDebounce = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => RenderNow());
        ScoreScroller.SizeChanged += (_, _) => { resizeDebounce.Stop(); resizeDebounce.Start(); };
        // A low window: the compact layout (no screen ever scrolls).
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Height < 800);
        DataContextChanged += (_, _) =>
        {
            if (DataContext is not SongViewModel vm)
                return;
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SongViewModel.Song))
                    RenderNow();
                else if (e.PropertyName == nameof(SongViewModel.Rendered))
                {
                    cursor = vm.Rendered is { } r ? new TabCursor(r) : null;
                    awaitedDrawn = (-2, false);
                    DrawMarkers(vm);
                }
            };
            vm.ResultsChanged += () => DrawMarkers(vm);
            vm.LoopPointsChanged += () => DrawMarkers(vm);
            vm.RenderRequested += RenderNow;
        };
    }

    private SongViewModel? ViewModel => DataContext as SongViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        animating = true;
        RequestFrame();
        // A song opened while this screen was hidden (library, editor) could not render: there was
        // no window to measure. Back on screen with the same size, nothing else would trigger it.
        Dispatcher.UIThread.Post(RenderNow, DispatcherPriority.Loaded);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        animating = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void RequestFrame() => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(OnFrame);

    // Screen-rate loop: position from the smoothed engine clock, then cursor and fretboard.
    private void OnFrame(TimeSpan _)
    {
        if (!animating)
            return;
        if (ViewModel is { } vm && vm.Song is { } song)
        {
            vm.UpdateFrame(vm.ClockPosition);
            UpdateCursor(vm, song);
            UpdateAwaited(vm, song);
            UpdateFps(vm);
        }
        RequestFrame();
    }

    private void UpdateCursor(SongViewModel vm, Song song)
    {
        int index = vm.CurrentEventIndex;
        if (cursor is null || index < 0)
        {
            CursorBar.IsVisible = false;
            return;
        }
        var next = index + 1 < song.Events.Count ? song.Events[index + 1] : null;
        if (cursor.CursorRect(song.Events[index], next, vm.NextProgress) is not { } rect)
        {
            CursorBar.IsVisible = false;
            return;
        }
        CursorBar.IsVisible = true;
        Canvas.SetLeft(CursorBar, rect.X);
        Canvas.SetTop(CursorBar, rect.Y);
        CursorBar.Height = rect.Height;

        // Keep the line being played in view (the score moves in its frame, never the page).
        double top = ScoreScroller.Offset.Y, viewport = ScoreScroller.Viewport.Height;
        if (vm.IsPlaying && (rect.Y < top || rect.Bottom > top + viewport))
            ScoreScroller.Offset = new Vector(0, Math.Max(0, rect.Y - 30));
    }

    // Frames actually drawn by the fretboard, per second, while playing.
    private void UpdateFps(SongViewModel vm)
    {
        var now = DateTime.UtcNow;
        if ((now - fpsWindowStart).TotalSeconds < 1)
            return;
        long drawn = Fretboard.FramesDrawn - fpsFrames;
        fpsFrames = Fretboard.FramesDrawn;
        double seconds = (now - fpsWindowStart).TotalSeconds;
        fpsWindowStart = now;
        vm.FpsText = vm.IsPlaying && vm.PlayFretboardVisible ? $"manche : {drawn / seconds:0} img/s" : "";
    }

    // Theme colours (lot 18: derived from the chosen base colour, changed in place).
    private static IBrush ThemeBrush(string key) =>
        Application.Current?.FindResource(key) as IBrush ?? Brushes.Gray;

    private static IBrush Faded(IBrush brush, double opacity) =>
        brush is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, opacity) : brush;

    private enum NoteState { Right, Wrong, Silent, Missed, Awaited }

    private static IBrush BrushOf(NoteState state) => state switch
    {
        NoteState.Right => ThemeBrush("GtNoteJuste"),
        NoteState.Wrong or NoteState.Silent => ThemeBrush("GtNoteFausse"),
        NoteState.Awaited => ThemeBrush("GtAccent"),
        _ => ThemeBrush("GtNoteOubliee"),
    };

    /// <summary>
    /// Lot 18: every judged note coloured where it is drawn, on the standard staff and on the
    /// tablature (a chord string by string: the strings not heard dashed), and under each judged
    /// beat a timing mark: a dot on the line when on time, left when early, right when late.
    /// </summary>
    private void DrawMarkers(SongViewModel vm)
    {
        MarkerLayer.Children.Clear();
        if (cursor is null || vm.Song is not { } song)
            return;
        foreach (var result in vm.Results.ByExpected.Values)
        {
            var expected = song.Events.FirstOrDefault(e => e.Id == result.ExpectedId);
            if (expected is null)
                continue;
            HashSet<int> silent = [];
            if (result.Kind == FaultKind.IncompleteChord)
            {
                // The engine's field is the mask of the expected notes not heard.
                for (int i = 0; i < expected.Notes.Count; i++)
                    if ((result.PlayedMidi & (1 << i)) != 0)
                        silent.Add(expected.Notes[i].String);
            }
            var state = result.Kind switch
            {
                FaultKind.Correct or FaultKind.Early or FaultKind.Late or FaultKind.IncompleteChord => NoteState.Right,
                FaultKind.Missed => NoteState.Missed,
                _ => NoteState.Wrong,
            };
            foreach (var mark in cursor.NoteMarks(expected))
                DrawNote(MarkerLayer, mark, silent.Contains(mark.String) ? NoteState.Silent : state);
            if (result.Kind != FaultKind.Missed && cursor.MarkerPoint(expected) is { } point)
                DrawTiming(point, result.OffsetMs);
        }
        foreach (var extra in vm.Results.Extras)
        {
            int index = song.EventIndexAt(extra.Position);
            if (index < 0)
                continue;
            var next = index + 1 < song.Events.Count ? song.Events[index + 1] : null;
            double to = next?.TimeSeconds ?? song.DurationSeconds, from = song.Events[index].TimeSeconds;
            double fraction = to > from ? (extra.Position - from) / (to - from) : 0;
            if (cursor.CursorRect(song.Events[index], next, fraction) is not { } rect)
                continue;
            var dot = new Ellipse { Width = 9, Height = 9, Fill = ThemeBrush("GtNoteFausse") };
            Canvas.SetLeft(dot, rect.X - 3);
            Canvas.SetTop(dot, rect.Bottom + 4);
            MarkerLayer.Children.Add(dot);
        }
        DrawLoopPoints(vm, song);
    }

    // A note's mark: its fret number boxed on the tablature, its head ringed on the staff.
    private static void DrawNote(Canvas layer, NoteMark mark, NoteState state)
    {
        var brush = BrushOf(state);
        bool dashed = state == NoteState.Silent;
        Shape shape;
        Rect box;
        if (mark.OnTab)
        {
            box = mark.Box.Inflate(new Thickness(4, 1));
            shape = new Rectangle { RadiusX = 4, RadiusY = 4 };
        }
        else
        {
            box = mark.Box.Inflate(2);
            shape = new Ellipse();
        }
        shape.Width = box.Width;
        shape.Height = box.Height;
        shape.Stroke = brush;
        shape.StrokeThickness = dashed ? 1.6 : 1.4;
        if (dashed)
            shape.StrokeDashArray = new AvaloniaList<double> { 2.5, 1.8 };
        else
            shape.Fill = Faded(brush, state == NoteState.Awaited ? 0.45 : 0.3);
        Canvas.SetLeft(shape, box.X);
        Canvas.SetTop(shape, box.Y);
        layer.Children.Add(shape);
    }

    private void DrawTiming(Point point, double offsetMs)
    {
        bool onTime = Math.Abs(offsetMs) <= SongViewModel.OnTimeMs;
        var tick = new Rectangle { Width = 1.5, Height = 10, Fill = ThemeBrush("GtDividerFort") };
        Canvas.SetLeft(tick, point.X - 0.75);
        Canvas.SetTop(tick, point.Y);
        MarkerLayer.Children.Add(tick);
        var brush = ThemeBrush(onTime ? "GtNoteJuste" : "GtNoteDecalee");
        double shift = Math.Clamp(offsetMs * 0.15, -24, 24);
        var dot = new Ellipse { Width = 7, Height = 7, Fill = brush };
        Canvas.SetLeft(dot, point.X + shift - 3.5);
        Canvas.SetTop(dot, point.Y + 1.5);
        MarkerLayer.Children.Add(dot);
        if (onTime)
            return;
        var label = new TextBlock
        {
            Text = $"{(offsetMs > 0 ? "+" : "−")}{Math.Abs(offsetMs):0} ms",
            FontSize = 10,
            Foreground = brush,
            FontFamily = Application.Current?.FindResource("GtFontMono") as FontFamily ?? FontFamily.Default,
        };
        Canvas.SetLeft(label, point.X + shift - 16);
        Canvas.SetTop(label, point.Y + 11);
        MarkerLayer.Children.Add(label);
    }

    // Wait mode: the notes the song waits for, filled in the accent on the score.
    private void UpdateAwaited(SongViewModel vm, Song song)
    {
        int index = vm.IsWaiting ? song.EventIndexAt(vm.Position + 1e-6) : -1;
        if (awaitedDrawn == (index, vm.IsWaiting))
            return;
        awaitedDrawn = (index, vm.IsWaiting);
        AwaitedLayer.Children.Clear();
        if (cursor is null || index < 0 || index >= song.Events.Count)
            return;
        foreach (var mark in cursor.NoteMarks(song.Events[index]))
            DrawNote(AwaitedLayer, mark, NoteState.Awaited);
    }

    // The ends of a loop between two points: "A" before its first note, "B" after its last one.
    private void DrawLoopPoints(SongViewModel vm, Song song)
    {
        if (cursor is null)
            return;
        var loopMark = ThemeBrush("GtAccent");
        void Mark(int index, string label, bool after)
        {
            var next = index + 1 < song.Events.Count ? song.Events[index + 1] : null;
            if (cursor.CursorRect(song.Events[index], next, after ? 0.85 : 0) is not { } rect)
                return;
            double x = after ? rect.X + 4 : rect.X - 8;
            var bar = new Rectangle { Width = 3, Height = rect.Height + 12, Fill = loopMark };
            Canvas.SetLeft(bar, x);
            Canvas.SetTop(bar, rect.Y - 6);
            MarkerLayer.Children.Add(bar);
            var tag = new Border
            {
                Background = loopMark,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 0),
                Child = new TextBlock { Text = label, Foreground = ThemeBrush("GtOnAccent"), FontSize = 11, FontWeight = FontWeight.Bold },
            };
            Canvas.SetLeft(tag, x - 4);
            Canvas.SetTop(tag, rect.Y - 22);
            MarkerLayer.Children.Add(tag);
        }
        if (vm.PointLoop is { } loop)
        {
            Mark(loop.FirstEvent, "A", after: false);
            Mark(loop.LastEvent, "B", after: true);
        }
        else if (vm.PendingLoopIndex is { } first)
        {
            Mark(first, "A", after: false);
        }
    }

    private void OnSheetPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ViewModel is not { Song: { } song } vm || cursor?.BeatIdAt(e.GetPosition(Sheet)) is not { } beatId)
            return;
        // A beat can be played several times (repeats): take the pass nearest to the current position.
        int best = -1;
        for (int i = 0; i < song.Events.Count; i++)
            if (song.Events[i].BeatId == beatId
                && (best < 0 || Math.Abs(song.Events[i].TimeSeconds - vm.Position) < Math.Abs(song.Events[best].TimeSeconds - vm.Position)))
                best = i;
        // Shift + click marks the ends of a loop between two points; a plain click moves there.
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            vm.PickLoopPoint(best);
        else
            vm.SeekToEvent(best);
    }

    private void RenderNow()
    {
        resizeDebounce.Stop();
        if (ViewModel is { } vm && TopLevel.GetTopLevel(this) is { } top)
            _ = vm.RenderAsync(ScoreScroller.Bounds.Width - 20, top.RenderScaling);
    }
}
