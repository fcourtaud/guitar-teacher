using Microsoft.AspNetCore.Http.Features;

namespace GuitarTeacher.Depot;

/// <summary>
/// « POST /contrib/upload » (the zip of one session, « Authorization: Bearer &lt;code&gt; ») and
/// « GET /contrib/ping » (is this code valid?). The answers say what went wrong in plain codes:
/// 401 unknown code, 413 too large, 415 not a session zip, 429 too many uploads, 507 quota full.
/// Logs carry the contributor's name and sizes, never a code or a content.
/// </summary>
public static class DepotEndpoints
{
    public static void Map(WebApplication app, DepotOptions options, TimeProvider clock)
    {
        var codes = new CodeBook(options.CodesFile);
        var store = new ContributorStore(options.Folder);
        var limiter = new RateLimiter(options.UploadsPerHour, clock);
        var log = app.Logger;

        app.MapGet("/contrib/ping", (HttpRequest request) =>
            codes.Find(Bearer(request)) is null ? Results.StatusCode(401) : Results.NoContent());

        app.MapPost("/contrib/upload", async (HttpContext context) =>
        {
            var request = context.Request;
            if (codes.Find(Bearer(request)) is not { } contributor)
            {
                log.LogWarning("Upload refused: unknown code");
                return Results.StatusCode(401);
            }
            if (request.ContentLength > options.MaxUploadBytes)
                return Refused(413, contributor, "too large");
            if (!string.Equals(request.ContentType?.Split(';')[0].Trim(), "application/zip", StringComparison.OrdinalIgnoreCase))
                return Refused(415, contributor, "not application/zip");
            if (store.SizeOf(contributor) + (request.ContentLength ?? 0) > options.QuotaBytes)
                return Refused(507, contributor, "quota full");
            if (!limiter.TryTake(contributor))
                return Refused(429, contributor, "too many uploads");

            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = options.MaxUploadBytes;

            string part;
            long received = 0;
            try
            {
                await using (var file = store.CreatePart(contributor, out part))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await request.Body.ReadAsync(buffer, context.RequestAborted)) > 0)
                    {
                        received += read;
                        if (received > options.MaxUploadBytes)
                        {
                            file.Close();
                            ContributorStore.Discard(part);
                            return Refused(413, contributor, "too large");
                        }
                        await file.WriteAsync(buffer.AsMemory(0, read), context.RequestAborted);
                    }
                }
            }
            catch (BadHttpRequestException)
            {
                return Refused(413, contributor, "too large");
            }

            if (SessionZip.Check(part, options.MaxUncompressedBytes) is { } reason)
            {
                ContributorStore.Discard(part);
                return Refused(415, contributor, reason);
            }
            if (store.SizeOf(contributor) > options.QuotaBytes)
            {
                ContributorStore.Discard(part);
                return Refused(507, contributor, "quota full");
            }
            string kept = store.Keep(contributor, part, clock.GetUtcNow());
            log.LogInformation("Session from {Contributor}: {Bytes} bytes, {File}", contributor, received, Path.GetFileName(kept));
            return Results.StatusCode(201);
        });

        IResult Refused(int status, string contributor, string why)
        {
            log.LogWarning("Upload from {Contributor} refused ({Status}): {Why}", contributor, status, why);
            return Results.StatusCode(status);
        }
    }

    private static string? Bearer(HttpRequest request) =>
        request.Headers.Authorization.ToString() is { } header && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header["Bearer ".Length..].Trim()
            : null;
}
