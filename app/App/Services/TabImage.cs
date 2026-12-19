using AlphaSkia;
using AlphaTab.Model;
using BridgeImage = AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage;
using AlphaTab.Rendering;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Services;

/// <summary>A few bars of a score drawn into one PNG (lot 12: for Claude to look at what it edited).</summary>
public static class TabImage
{
    /// <param name="from">First bar, from 1.</param>
    /// <param name="count">Number of bars.</param>
    /// <param name="width">Width in pixels at scale 1.</param>
    public static byte[] RenderPng(Score score, int trackIndex, int from, int count, double width, double scale = 1.5)
    {
        lock (Core.Songs.AlphaTabGate.Lock)
            return RenderUnlocked(score, trackIndex, from, count, width, scale);
    }

    private static byte[] RenderUnlocked(Score score, int trackIndex, int from, int count, double width, double scale)
    {
        var settings = new AlphaTab.Settings();
        settings.Core.Engine = "skia";
        settings.Display.Scale = scale;
        settings.Display.StartBar = from;
        settings.Display.BarCount = count;

        var parts = new List<(BridgeImage Image, double X, double Y, double Width, double Height)>();
        double totalWidth = 0, totalHeight = 0;
        Exception? error = null;
        try
        {
            var renderer = new ScoreRenderer(settings) { Width = width * scale };
            renderer.PartialLayoutFinished.On(r => renderer.RenderResult(r.Id));
            renderer.PartialRenderFinished.On(r =>
            {
                if (r.RenderResult is BridgeImage image)
                    parts.Add((image, r.X, r.Y, r.Width, r.Height));
            });
            renderer.RenderFinished.On(r =>
            {
                totalWidth = r.TotalWidth;
                totalHeight = r.TotalHeight;
            });
            renderer.Error.On(e => error = e);
            renderer.RenderScore(score, [trackIndex]);
            if (error is not null)
                throw new InvalidOperationException(Lang.F(Ui.TabImage_RenduTablatureImpossible, error.Message));
            if (totalWidth < 1 || totalHeight < 1)
                throw new InvalidOperationException(Ui.TabImage_RenduTablatureVide);

            using var canvas = new AlphaSkiaCanvas();
            canvas.BeginRender((int)Math.Ceiling(totalWidth), (int)Math.Ceiling(totalHeight), 1);
            canvas.Color = AlphaSkiaCanvas.RgbaToColor(255, 255, 255, 255);
            canvas.FillRect(0, 0, (float)totalWidth, (float)totalHeight);
            foreach (var part in parts)
                canvas.DrawImage(part.Image.Image, (float)part.X, (float)part.Y, (float)part.Width, (float)part.Height);
            using var result = canvas.EndRender() ?? throw new InvalidOperationException(Ui.TabImage_RenduTablatureVide);
            return result.ToPng() ?? throw new InvalidOperationException(Ui.TabImage_ImageTablatureVide);
        }
        finally
        {
            foreach (var part in parts)
                part.Image.Dispose();
        }
    }
}
