// While developing nothing is kept: every change shows at once. The worker of the published site is
// service-worker.published.js. This one also clears what a published site on the same address left behind.
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', event => event.waitUntil((async () => {
  for (const key of await caches.keys()) await caches.delete(key);
  await self.clients.claim();
})()));
