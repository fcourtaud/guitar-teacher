using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace GuitarTeacher.App.Controls;

/// <summary>Score of each session (0 to 100 %), oldest on the left: the progress on a song.</summary>
public sealed class ScoreChart : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ScoresProperty =
        AvaloniaProperty.Register<ScoreChart, IReadOnlyList<double>?>(nameof(Scores));

    static ScoreChart() => AffectsRender<ScoreChart>(ScoresProperty);

    public IReadOnlyList<double>? Scores { get => GetValue(ScoresProperty); set => SetValue(ScoresProperty, value); }

    private static IPen GridPen = new Pen(Brushes.Gray, 1);
    private static IPen LinePen = new Pen(Brushes.Gray, 2.5);
    private static IBrush PointBrush = Brushes.Gray;
    private static IBrush LabelBrush = Brushes.Gray;
    private static Core.Settings.ThemePalette? brushesFor;

    // Lot 18: the chart takes the theme's colours.
    private static void UsePalette(Core.Settings.ThemePalette p)
    {
        if (ReferenceEquals(brushesFor, p))
            return;
        brushesFor = p;
        static SolidColorBrush B(Core.Settings.Rgb c) => new(Services.ThemeService.ToColor(c));
        GridPen = new Pen(B(p.StrongBorder), 1);
        LinePen = new Pen(B(p.Accent), 2.5);
        PointBrush = B(p.Title);
        LabelBrush = B(p.Muted);
    }
    private static readonly Typeface Font = new(new FontFamily("fonts:Inter#Inter"));

    public override void Render(DrawingContext context)
    {
        UsePalette(Services.ThemeService.Current);
        const double left = 40, right = 12, top = 10, bottom = 22;
        double width = Bounds.Width - left - right, height = Bounds.Height - top - bottom;
        if (width <= 0 || height <= 0)
            return;

        foreach (int level in new[] { 0, 50, 100 })
        {
            double y = top + height * (1 - level / 100.0);
            context.DrawLine(GridPen, new Point(left, y), new Point(left + width, y));
            Text(context, $"{level} %", new Point(4, y - 7));
        }

        var scores = Scores ?? [];
        if (scores.Count == 0)
            return;
        double step = scores.Count > 1 ? width / (scores.Count - 1) : 0;
        Point PointAt(int i) => new(left + (scores.Count > 1 ? i * step : width / 2), top + height * (1 - Math.Clamp(scores[i], 0, 100) / 100.0));

        for (int i = 1; i < scores.Count; i++)
            context.DrawLine(LinePen, PointAt(i - 1), PointAt(i));
        for (int i = 0; i < scores.Count; i++)
            context.DrawEllipse(PointBrush, null, PointAt(i), 4, 4);
        Text(context, "1re séance", new Point(left, top + height + 4));
        if (scores.Count > 1)
            Text(context, $"{scores.Count}e", new Point(left + width - 20, top + height + 4));
    }

    private static void Text(DrawingContext context, string text, Point at) =>
        context.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, 11, LabelBrush), at);
}
