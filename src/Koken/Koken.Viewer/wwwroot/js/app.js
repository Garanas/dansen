// Small helpers the app calls from .NET (IJSRuntime): storage, light or dark, sharing.
window.koken = {
  getItem(key) { try { return localStorage.getItem(key); } catch { return null; } },
  setItem(key, value) { try { localStorage.setItem(key, value); } catch { } },

  // Keep in step with js/mode.js, which runs before the first paint. "auto" follows the system setting.
  applyMode(mode) {
    const media = matchMedia('(prefers-color-scheme: dark)');
    const show = () => document.documentElement.setAttribute('data-mode',
      koken.mode === 'light' || koken.mode === 'dark' ? koken.mode : media.matches ? 'dark' : 'light');
    if (!koken.mode) media.addEventListener('change', show);
    koken.mode = mode;
    show();
  },

  // The phone's own share sheet (Web Share) where there is one, else the link on the clipboard.
  // Answers 'shared', 'cancelled', 'copied' or 'failed'.
  async share(title, text, url) {
    const data = { title, text, url: new URL(url, document.baseURI).href };
    if (navigator.share && (!navigator.canShare || navigator.canShare(data))) {
      try { await navigator.share(data); return 'shared'; }
      catch (e) { if (e && e.name === 'AbortError') return 'cancelled'; }
    }
    try { await navigator.clipboard.writeText(data.url); return 'copied'; } catch { return 'failed'; }
  },
  canShare() { return !!navigator.share; },
  online() { return navigator.onLine !== false; },
  focus(id) { document.getElementById(id)?.focus(); },
};
