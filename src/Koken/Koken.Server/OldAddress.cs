namespace Koken.Server;

/// <summary>The address the site had before (Moved:From) goes on to the one it has now (Moved:To). Not in the
/// proxy: the app is kept on the device, so a phone that knows the old address opens its copy and never sees a
/// redirect. Only a new service worker reaches it, so the old address serves one that clears that copy.</summary>
internal static class OldAddress
{
    public static void UseOldAddress(this WebApplication app)
    {
        if (app.Configuration["Moved:From"] is not { Length: > 0 } from || app.Configuration["Moved:To"] is not { Length: > 0 } to)
        {
            return;
        }

        app.Use((context, next) =>
        {
            if (!string.Equals(context.Request.Host.Host, from, StringComparison.OrdinalIgnoreCase))
            {
                return next(context);
            }

            if (context.Request.Path == "/service-worker.js")
            {
                context.Response.Headers.CacheControl = "no-cache";
                return Results.Text(Goodbye(to), "text/javascript").ExecuteAsync(context);
            }

            // The browser keeps what follows the #: a shared shopping list arrives as well.
            context.Response.Redirect($"{to}{context.Request.Path.ToUriComponent()}{context.Request.QueryString}", permanent: true);
            return Task.CompletedTask;
        });
    }

    private static string Goodbye(string to) => $$"""
        self.addEventListener('install', () => self.skipWaiting());
        self.addEventListener('activate', event => event.waitUntil((async () => {
          for (const key of await caches.keys()) await caches.delete(key);
          await self.registration.unregister();
          for (const page of await self.clients.matchAll({ type: 'window' })) {
            const url = new URL(page.url);
            page.navigate('{{to}}' + url.pathname + url.search + url.hash).catch(() => { });
          }
        })()));
        """;
}
