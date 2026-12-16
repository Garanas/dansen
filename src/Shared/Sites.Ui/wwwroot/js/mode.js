// Light or dark before the first paint. A file rather than an inline script, so the Content-Security-Policy can
// refuse every inline script. The site says under which key its choice is kept:
//   <script src="_content/Sites.Ui/js/mode.js" data-key="koken.weergave"></script>
(function () {
  var key = document.currentScript.dataset.key;
  var system = matchMedia('(prefers-color-scheme: dark)');
  function saved() { try { return localStorage.getItem(key) || 'auto'; } catch (e) { return 'auto'; } }
  function show() {
    var mode = saved();
    if (mode !== 'light' && mode !== 'dark') mode = system.matches ? 'dark' : 'light';
    document.documentElement.setAttribute('data-mode', mode);
  }
  window.sitesMode = {
    get: saved,
    set: function (mode) { try { localStorage.setItem(key, mode); } catch (e) { } show(); },
  };
  system.addEventListener('change', show);
  // Another tab, or a page shown in a frame.
  addEventListener('storage', function (e) { if (e.key === key) show(); });
  show();
})();
