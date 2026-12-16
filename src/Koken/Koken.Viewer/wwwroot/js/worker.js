// Keeps Koken on the device (service-worker.js). A new version that was fetched during an earlier visit takes
// over now, at the start, when nothing has been typed yet; other open tabs go on with what they have.
if ('serviceWorker' in navigator) (async () => {
  const workers = navigator.serviceWorker;
  const before = await workers.getRegistration();
  if (before?.waiting) {
    workers.addEventListener('controllerchange', () => location.reload(), { once: true });
    before.waiting.postMessage('activate');
  }
  const now = await workers.register('service-worker.js', { updateViaCache: 'none' });
  // An installed app can stay open for days.
  document.addEventListener('visibilitychange', () => { if (!document.hidden) now.update().catch(() => { }); });
})().catch(() => { });
