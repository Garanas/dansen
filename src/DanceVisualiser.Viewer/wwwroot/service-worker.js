// Always the newest site: nothing is kept here, every request goes to the server.
// Pages and files without a hash in their name are revalidated on every visit (a cheap 304 when
// unchanged), so a deploy shows up on the next load even when a browser would rather reuse its copy.
// Files with a hash in their name (most of _framework/) never change and are left to the browser cache.
// No manifest: the site is not meant to be installed. Without a network a page gets a short Dutch notice.

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', event => event.waitUntil((async () => {
  // Nothing is cached by this worker; clear whatever an earlier one may have left.
  for (const key of await caches.keys()) await caches.delete(key);
  await self.clients.claim();
})()));

// "name.0123456789.ext": the fingerprint Blazor puts in the names of the framework files.
const fingerprinted = /\.[a-z0-9]{10}\.[a-z0-9]+$/i;

self.addEventListener('fetch', event => {
  const request = event.request;
  if (request.method !== 'GET') return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;     // fonts, map tiles, the address search
  if (url.pathname.startsWith('/api/')) return;        // the API sets its own caching
  if (fingerprinted.test(url.pathname)) return;

  event.respondWith(fetch(request, { cache: 'no-cache' }).catch(() =>
    request.mode === 'navigate' ? offline() : Response.error()));
});

function offline() {
  const html = `<!DOCTYPE html><html lang="nl"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1"><title>Dansen</title>
<style>body{font-family:system-ui,sans-serif;display:grid;place-items:center;min-height:100vh;margin:0;
background:#fbf8f4;color:#1e1b18;text-align:center}@media (prefers-color-scheme:dark){body{background:#171412;color:#f3eee8}}
button{font:inherit;padding:.5rem 1.25rem;border-radius:999px;border:1px solid currentColor;background:none;color:inherit;cursor:pointer}</style>
</head><body><main><p>Geen verbinding. Dansen laadt weer zodra je online bent.</p>
<button onclick="location.reload()">Opnieuw proberen</button></main></body></html>`;
  return new Response(html, { status: 503, headers: { 'Content-Type': 'text/html; charset=utf-8' } });
}
