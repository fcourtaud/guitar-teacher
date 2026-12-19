using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;

namespace GuitarTeacher.App.Controls;

/// <summary>
/// Analogue VU meter for the tuner: cream face, ±50 cents over ±50 degrees, a green zone for "in
/// tune" and red ones for large deviations. The needle eases to its angle with a slight overshoot.
/// </summary>
public sealed class VuMeterControl : Control
{
    public static readonly StyledProperty<double> AngleProperty =
        AvaloniaProperty.Register<VuMeterControl, double>(nameof(Angle), -50);

    public static readonly StyledProperty<string?> NoteProperty =
        AvaloniaProperty.Register<VuMeterControl, string?>(nameof(Note));

    public static readonly StyledProperty<bool> InTuneProperty =
        AvaloniaProperty.Register<VuMeterControl, bool>(nameof(InTune));

    static VuMeterControl()
    {
        AffectsRender<VuMeterControl>(AngleProperty, NoteProperty, InTuneProperty);
    }

    public VuMeterControl()
    {
        Transitions =
        [
            new DoubleTransition { Property = AngleProperty, Duration = TimeSpan.FromMilliseconds(350), Easing = new BackEaseOut() },
        ];
    }

    /// <summary>Needle angle in degrees: one per cent, −50 to +50.</summary>
    public double Angle { get => GetValue(AngleProperty); set => SetValue(AngleProperty, value); }

    public string? Note { get => GetValue(NoteProperty); set => SetValue(NoteProperty, value); }

    public bool InTune { get => GetValue(InTuneProperty); set => SetValue(InTuneProperty, value); }

    private static readonly FontFamily Face = new("fonts:Inter#Inter");
    private static readonly IBrush Case = new SolidColorBrush(Color.Parse("#2B2B2D"));
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#2B2B2D"));
    private static readonly IBrush Legend = new SolidColorBrush(Color.Parse("#7A6A48"));
    private static readonly IBrush InTuneInk = new SolidColorBrush(Color.Parse("#2F7D4F"));
    private static readonly IPen Scale = new Pen(Ink, 1.5);
    private static readonly IPen GreenZone = new Pen(new SolidColorBrush(Color.Parse("#2F7D4F")), 9);
    private static readonly IPen RedZone = new Pen(new SolidColorBrush(Color.Parse("#A3352E")), 9);
    private static readonly IPen NeedlePen = new Pen(new SolidColorBrush(Color.Parse("#1D1F20")), 2.5, lineCap: PenLineCap.Round);
    private static readonly IPen NeedleTip = new Pen(new SolidColorBrush(Color.Parse("#A3352E")), 3, lineCap: PenLineCap.Round);
    private static readonly IBrush Pivot = new SolidColorBrush(Color.Parse("#1D1F20"));
    private static readonly IBrush PivotCap = new SolidColorBrush(Color.Parse("#98989B"));

    // Drawn in a 440 × 260 design space, scaled to the control.
    private const double DesignWidth = 440, DesignHeight = 260, CentreX = 220, CentreY = 250;

    public override void Render(DrawingContext context)
    {
        double scale = Math.Min(Bounds.Width / (DesignWidth + 28), Bounds.Height / (DesignHeight + 28));
        if (scale <= 0)
            return;
        double width = (DesignWidth + 28) * scale, height = (DesignHeight + 28) * scale;
        var origin = new Point((Bounds.Width - width) / 2, (Bounds.Height - height) / 2);

        context.DrawRectangle(Case, null, new Rect(origin, new Size(width, height)), 16 * scale, 16 * scale);
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin.X + 14 * scale, origin.Y + 14 * scale));
        using var clip = context.PushClip(new RoundedRect(new Rect(0, 0, DesignWidth, DesignHeight), 8));

        var face = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.85, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0.85, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.85, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.85, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#FFF8E6"), 0), new GradientStop(Color.Parse("#ECDFBF"), 1) },
        };
        context.FillRectangle(face, new Rect(0, 0, DesignWidth, DesignHeight));

        context.DrawGeometry(null, Scale, Arc(-50, 50, 170));
        context.DrawGeometry(null, GreenZone, Arc(-5, 5, 176));
        context.DrawGeometry(null, RedZone, Arc(-50, -30, 176));
        context.DrawGeometry(null, RedZone, Arc(30, 50, 176));
        for (int cents = -50; cents <= 50; cents += 5)
        {
            bool major = cents % 25 == 0;
            context.DrawLine(new Pen(Ink, major ? 2.5 : 1.2), At(cents, 170), At(cents, major ? 150 : 160));
        }
        foreach (int cents in new[] { -50, -25, 0, 25, 50 })
        {
            string label = cents > 0 ? $"+{cents}" : cents < 0 ? $"−{-cents}" : "0";
            DrawText(context, label, At(cents, 192), 15, FontWeight.Bold, Ink, centred: true);
        }
        DrawText(context, "CENTS", new Point(404, 218), 12, FontWeight.Bold, Legend, centred: false, alignRight: true);
        if (!string.IsNullOrEmpty(Note))
            DrawText(context, Note, new Point(30, 196), 40, FontWeight.Bold, InTune ? InTuneInk : Ink, centred: false);

        double angle = Math.Clamp(Angle, -56, 56);
        context.DrawLine(NeedlePen, new Point(CentreX, CentreY), At(angle, 192));
        context.DrawLine(NeedleTip, At(angle, 186), At(angle, 192));

        context.FillRectangle(Case, new Rect(0, 238, DesignWidth, 22));
        context.DrawEllipse(Pivot, null, new Point(CentreX, CentreY), 14, 14);
        context.DrawEllipse(PivotCap, null, new Point(CentreX, CentreY), 5, 5);
    }

    private static Point At(double cents, double radius)
    {
        double a = cents * Math.PI / 180;
        return new Point(CentreX + radius * Math.Sin(a), CentreY - radius * Math.Cos(a));
    }

    private static StreamGeometry Arc(double from, double to, double radius)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(At(from, radius), false);
        g.ArcTo(At(to, radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
        g.EndFigure(false);
        return geometry;
    }

    private static void DrawText(DrawingContext context, string text, Point at, double size, FontWeight weight, IBrush brush,
                                 bool centred, bool alignRight = false)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                          new Typeface(Face, FontStyle.Normal, weight), size, brush);
        double x = centred ? at.X - formatted.Width / 2 : alignRight ? at.X - formatted.Width : at.X;
        double y = centred ? at.Y - formatted.Height / 2 : at.Y;
        context.DrawText(formatted, new Point(x, y));
    }
}
