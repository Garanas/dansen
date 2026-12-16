using Sites.Api;

namespace Sites.Server;

/// <summary>The photos: anyone may look, only the administrator may add one. A site deletes a photo itself,
/// when nothing of it shows the photo any more.</summary>
public static class PhotoEndpoints
{
    public static void MapPhotoEndpoints(this IEndpointRouteBuilder app)
    {
        // A photo's name is random and never reused, so the browser may keep it for good.
        app.MapGet(SharedRoutes.Photos.ByName, (string name, PhotoStore photos, HttpContext context) =>
        {
            if (photos.Find(name) is not string path)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.File(path, PhotoStore.ContentType(name));
        });

        // Older photos have no small version: then the photo itself, kept only a day so a small version
        // made later is still picked up.
        app.MapGet(SharedRoutes.Photos.SmallByName, (string name, PhotoStore photos, HttpContext context) =>
        {
            if (photos.FindSmall(name) is string small)
            {
                context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                return Results.File(small, PhotoStore.ContentType(small));
            }

            if (photos.Find(name) is not string path)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "public, max-age=86400";
            return Results.File(path, PhotoStore.ContentType(name));
        });

        RouteGroupBuilder admin = app.MapGroup("").RequireAuthorization();

        // The body is the image itself (image/jpeg, image/png or image/webp), not a form: a JSON-only API
        // keeps its SameSite and preflight protection, and no form parsing is needed.
        admin.MapPost(SharedRoutes.Photos.Base, async (HttpRequest request, PhotoStore photos, CancellationToken ct) =>
        {
            if (request.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            {
                return Problems.Refuse("Stuur de foto als JPEG, PNG of WebP.", "photo");
            }

            (string? name, string? problem) = await photos.SaveAsync(request.Body, ct);
            return name is null
                ? Problems.Refuse(problem!, "photo")
                : Results.Created(SharedRoutes.Photos.For(name), new PhotoDto(name));
        });

        admin.MapPost(SharedRoutes.Photos.SmallByName, async (string name, HttpRequest request, PhotoStore photos, CancellationToken ct) =>
        {
            if (photos.Find(name) is null)
            {
                return Results.NotFound();
            }

            if (request.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            {
                return Problems.Refuse("Stuur de foto als JPEG, PNG of WebP.", "photo");
            }

            string? problem = await photos.SaveSmallAsync(name, request.Body, ct);
            return problem is null
                ? Results.Created(SharedRoutes.Photos.SmallFor(name), new PhotoDto(name))
                : Problems.Refuse(problem, "photo");
        });
    }
}
