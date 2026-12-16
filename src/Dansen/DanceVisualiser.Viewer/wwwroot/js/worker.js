// Always the newest site (see service-worker.js); the worker itself is never taken from the HTTP cache.
// A file rather than an inline script, so the Content-Security-Policy can refuse every inline script.
if ('serviceWorker' in navigator) {
  navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' }).catch(() => { });
}
