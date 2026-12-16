// Light or dark before the first paint, from the saved setting (see applyMode in app.js). A file rather
// than an inline script, so the Content-Security-Policy can refuse every inline script.
(function () {
  var mode = 'auto';
  try { mode = JSON.parse(localStorage.getItem('dansen.instellingen.v1') || '{}').mode || 'auto'; } catch (e) { }
  if (mode !== 'light' && mode !== 'dark') mode = matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  document.documentElement.setAttribute('data-mode', mode);
})();
