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
  // The same two lost feet as Components/Problem.razor, with the site's colours (no CSS of the site offline).
  const html = `<!DOCTYPE html><html lang="nl"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1"><title>Geen verbinding · Dansen</title>
<style>body{font-family:system-ui,sans-serif;display:grid;place-items:center;min-height:100vh;margin:0;padding:0 24px;
background:#fbf8f4;color:#1e1b18;text-align:center}main{max-width:420px}h1{font-size:26px;margin:12px 0 8px}p{color:#6b635b;line-height:1.5}
svg{width:160px}.t{fill:none;stroke:#b3aaa0;stroke-width:2;stroke-dasharray:2 7;stroke-linecap:round}
button{font:600 15px system-ui,sans-serif;min-height:44px;padding:0 22px;border-radius:999px;border:0;background:#c2362f;color:#fff;cursor:pointer}
@media (prefers-color-scheme:dark){body{background:#171412;color:#f3eee8}p{color:#b3aaa0}.t{stroke:#6b635b}}</style>
</head><body><main><svg viewBox="0 0 160 110" aria-hidden="true"><path class="t" d="M10 98c22-6 30-30 52-30s30 22 52 8 22-40 38-52"/>
<ellipse cx="58" cy="54" rx="10" ry="17" fill="#2a6fd0" transform="rotate(-26 58 54)"/><ellipse cx="100" cy="44" rx="10" ry="17" fill="#d4467e" transform="rotate(34 100 44)"/></svg>
<h1>Geen verbinding</h1><p>Je lijkt offline te zijn. Zodra je weer verbinding hebt, laadt Dansen gewoon weer.</p>
<button onclick="location.reload()">Opnieuw proberen</button></main></body></html>`;
  return new Response(html, { status: 503, headers: { 'Content-Type': 'text/html; charset=utf-8' } });
}
