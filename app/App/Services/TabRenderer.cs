using AlphaTab.Model;
using AlphaTab.Platform.Skia.AlphaSkiaBridge;
using AlphaTab.Rendering;
using AlphaTab.Rendering.Utils;
using Avalonia.Media.Imaging;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Services;

/// <summary>One rendered piece of the score, placed in device-independent pixels.</summary>
public sealed record RenderedPart(Bitmap Image, double X, double Y, double Width, double Height);

/// <summary>
/// The rendered score. <see cref="Bounds"/> (where each beat is drawn, for the cursor) is in
/// alphaTab units: divide by <see cref="Scale"/> to get device-independent pixels.
/// </summary>
public sealed record RenderedScore(IReadOnlyList<RenderedPart> Parts, double Width, double Height, BoundsLookup? Bounds, double Scale);

/// <summary>
/// Draws a track with alphaTab's Skia engine into bitmaps (no browser, no SVG library).
/// Renders at the screen's pixel density for sharp text. Thread-safe per call: run it off the UI thread.
/// </summary>
public static class TabRenderer
{
    /// <summary>
    /// Renders a track. <paramref name="ink"/>: the theme's light ink, for the dark song screen (lot 18);
    /// without it, black on transparent, for a white sheet. Note bounds are kept, for the marks drawn on each note.
    /// </summary>
    public static RenderedScore Render(Score score, int trackIndex, double width, double renderScaling, Core.Settings.ThemePalette? ink = null)
    {
        lock (Core.Songs.AlphaTabGate.Lock)
            return RenderUnlocked(score, trackIndex, width, renderScaling, ink);
    }

    private static AlphaTab.Model.Color Ink(Core.Settings.Rgb c) => new(c.R, c.G, c.B, 0xFF);

    private static RenderedScore RenderUnlocked(Score score, int trackIndex, double width, double renderScaling, Core.Settings.ThemePalette? palette)
    {
        double scale = Math.Max(1.0, renderScaling);
        var settings = new AlphaTab.Settings();
        settings.Core.Engine = "skia";
        settings.Core.IncludeNoteBounds = true;
        settings.Display.Scale = scale;
        if (palette is { } p)
        {
            var ink = settings.Display.Resources;
            ink.MainGlyphColor = Ink(p.Text);
            ink.SecondaryGlyphColor = Ink(p.Muted);
            ink.ScoreInfoColor = Ink(p.Title);
            ink.StaffLineColor = Ink(p.StaffLine);
            ink.BarSeparatorColor = Ink(p.BarLine);
            ink.BarNumberColor = Ink(p.Faint);
        }

        var parts = new List<RenderedPart>();
        double totalWidth = 0, totalHeight = 0;
        Exception? error = null;

        var renderer = new ScoreRenderer(settings) { Width = width * scale };
        renderer.PartialLayoutFinished.On(r => renderer.RenderResult(r.Id));
        renderer.PartialRenderFinished.On(r =>
        {
            if (r.RenderResult is not AlphaSkiaImage image)
                return;
            using (image)
            {
                var png = image.Image.ToPng() ?? throw new InvalidOperationException(Ui.TabRenderer_ImageTablatureVide);
                using var stream = new MemoryStream(png);
                parts.Add(new RenderedPart(new Bitmap(stream), r.X / scale, r.Y / scale, r.Width / scale, r.Height / scale));
            }
        });
        renderer.RenderFinished.On(r =>
        {
            totalWidth = r.TotalWidth / scale;
            totalHeight = r.TotalHeight / scale;
        });
        renderer.Error.On(e => error = e);
        renderer.RenderScore(score, [trackIndex]);
        if (error is not null)
            throw new InvalidOperationException(Lang.F(Ui.TabRenderer_RenduTablatureImpossible, error.Message));
        return new RenderedScore(parts, totalWidth, totalHeight, renderer.BoundsLookup, scale);
    }
}
