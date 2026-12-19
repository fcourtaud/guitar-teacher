using Avalonia.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace GuitarTeacher.App.Services;

/// <summary>
/// Renders the pages of a PDF (or loads a picture) for the correction screen.
/// Uses the PDF renderer built into Windows: no extra library.
/// </summary>
public static class PdfPages
{
    /// <summary>Each page as a PNG image, <paramref name="width"/> pixels wide; a picture is returned as is.</summary>
    public static async Task<IReadOnlyList<byte[]>> RenderPngAsync(string path, uint width = 1400)
    {
        if (!Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            return [await File.ReadAllBytesAsync(path)];

        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        var document = await PdfDocument.LoadFromFileAsync(file);
        var pages = new List<byte[]>();
        for (uint i = 0; i < document.PageCount; i++)
        {
            using var page = document.GetPage(i);
            using var stream = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = width });
            stream.Seek(0);
            await using var png = stream.AsStreamForRead();
            using var copy = new MemoryStream();
            await png.CopyToAsync(copy);
            pages.Add(copy.ToArray());
        }
        return pages;
    }

    /// <summary>
    /// One page (from 1) as a PNG image, <paramref name="width"/> pixels wide, with the page count;
    /// a picture is its single page, returned as is. Lot 16: Claude reads the teacher's sheet page
    /// by page through the MCP server.
    /// </summary>
    public static async Task<(byte[] Png, int PageCount)> RenderPagePngAsync(string path, int page, uint width)
    {
        if (!Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            if (page != 1)
                throw new ArgumentOutOfRangeException(nameof(page), "une image n'a qu'une page");
            return (await File.ReadAllBytesAsync(path), 1);
        }

        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        var document = await PdfDocument.LoadFromFileAsync(file);
        if (page < 1 || page > document.PageCount)
            throw new ArgumentOutOfRangeException(nameof(page), $"le PDF a {document.PageCount} page(s)");
        using var pdfPage = document.GetPage((uint)(page - 1));
        using var stream = new InMemoryRandomAccessStream();
        await pdfPage.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = width });
        stream.Seek(0);
        await using var png = stream.AsStreamForRead();
        using var copy = new MemoryStream();
        await png.CopyToAsync(copy);
        return (copy.ToArray(), (int)document.PageCount);
    }

    public static async Task<IReadOnlyList<Bitmap>> RenderAsync(string path)
    {
        var pages = await RenderPngAsync(path);
        return pages.Select(png => new Bitmap(new MemoryStream(png))).ToList();
    }
}
