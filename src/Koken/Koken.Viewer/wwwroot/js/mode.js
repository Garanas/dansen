// Light or dark before the first paint, from the saved choice (see applyMode in app.js). A file rather than an
// inline script, so the Content-Security-Policy can refuse every inline script.
(function () {
  var mode = null;
  try { mode = localStorage.getItem('koken.weergave.v1'); } catch (e) { }
  if (mode !== 'light' && mode !== 'dark') mode = matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  document.documentElement.setAttribute('data-mode', mode);
})();
