// Koken without a network. The shopping list has to open in a shop without reception, so:
// - the app itself comes from a copy on the device, whole and of one version (service-worker-assets.js lists
//   every file with its hash). A new version is fetched in the background and takes over on the next visit
//   (js/worker.js);
// - recipes, ingredients and units come from the server, and from the last copy when it does not answer;
// - photos never change under their name, so a copy is as good;
// - signing in and everything in Beheer (cache: 'no-store') always goes to the server.
self.importScripts('./service-worker-assets.js');

const app = `koken-app-${self.assetsManifest.version}`;
const data = 'koken-gegevens-v1';
const photos = 'koken-fotos-v1';
const mostPhotos = 150;
const patience = 3000;                                  // with one bar of reception, what is kept is better than waiting

self.addEventListener('install', event => event.waitUntil((async () => {
  const files = self.assetsManifest.assets
    .filter(a => !a.url.startsWith('service-worker'))
    .map(a => new Request(a.url, { integrity: a.hash, cache: 'no-cache' }));
  await (await caches.open(app)).addAll(files);
})()));

self.addEventListener('activate', event => event.waitUntil((async () => {
  for (const key of await caches.keys()) if (key.startsWith('koken-app-') && key !== app) await caches.delete(key);
  await self.clients.claim();
  // So the list can be added to without a network after a single visit.
  const kept = await caches.open(data);
  await Promise.allSettled(['/api/recipes', '/api/ingredients', '/api/units'].map(url => kept.add(url)));
})()));

self.addEventListener('message', event => { if (event.data === 'activate') self.skipWaiting(); });

self.addEventListener('fetch', event => {
  const request = event.request;
  const url = new URL(request.url);
  if (request.method !== 'GET' || url.origin !== self.location.origin) return;
  if (url.pathname.startsWith('/api/photos/')) event.respondWith(photo(request));
  else if (url.pathname.startsWith('/api/auth/') || request.cache === 'no-store') return;
  else if (url.pathname.startsWith('/api/')) event.respondWith(fresh(event));
  // Every address without a file name is a page of the app.
  else if (request.mode === 'navigate') { if (!/\.[a-z0-9]+$|^\/healthz$/i.test(url.pathname)) event.respondWith(file('/index.html', request)); }
  else event.respondWith(file(request, request));
});

async function file(wanted, request) {
  return await (await caches.open(app)).match(wanted) ?? fetch(request);
}

async function fresh(event) {
  const cache = await caches.open(data);
  const kept = await cache.match(event.request);
  const answer = fetch(event.request).then(async response => {
    if (response.ok) await cache.put(event.request, response.clone());
    else if (response.status === 404) await cache.delete(event.request);
    // While the site restarts the proxy answers 502 and the like.
    return response.status >= 500 && kept ? kept : response;
  });
  if (!kept) return answer;
  event.waitUntil(answer.catch(() => { }));
  return Promise.race([answer.catch(() => kept), new Promise(done => setTimeout(() => done(kept), patience))]);
}

async function photo(request) {
  const cache = await caches.open(photos);
  const kept = await cache.match(request);
  if (kept) return kept;
  const response = await fetch(request);
  if (response.ok) {
    await cache.put(request, response.clone());
    for (const old of (await cache.keys()).slice(0, -mostPhotos)) await cache.delete(old);
  }
  return response;
}
