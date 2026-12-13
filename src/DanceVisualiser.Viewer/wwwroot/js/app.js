// Small helpers the app calls from .NET (IJSRuntime): storage, light or dark, dialogs, files and the clipboard.
window.dansen = {
  getItem(key) { try { return localStorage.getItem(key); } catch { return null; } },
  setItem(key, value) { try { localStorage.setItem(key, value); } catch { } },
  removeItem(key) { try { localStorage.removeItem(key); } catch { } },

  // Keep in step with js/mode.js, which runs before the first paint. "auto" follows the system setting.
  applyMode(mode) {
    const media = window.matchMedia('(prefers-color-scheme: dark)');
    const resolved = mode === 'light' || mode === 'dark' ? mode : (media.matches ? 'dark' : 'light');
    document.documentElement.setAttribute('data-mode', resolved);
    if (!window.dansen._listening) {
      window.dansen._listening = true;
      media.addEventListener('change', () => {
        let saved = 'auto';
        try { saved = JSON.parse(localStorage.getItem('dansen.instellingen.v1') || '{}').mode || 'auto'; } catch { }
        if (saved === 'auto') document.documentElement.setAttribute('data-mode', media.matches ? 'dark' : 'light');
      });
    }
  },

  // Native <dialog>: modal, Escape closes it; a click on the backdrop (the dialog itself) closes it too.
  openDialog(dialog) {
    if (!dialog || dialog.open) return;
    if (!dialog._backdrop) {
      dialog._backdrop = true;
      dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
    }
    dialog.showModal();
  },
  closeDialog(dialog) { if (dialog && dialog.open) dialog.close(); },

  download(name, text) {
    const url = URL.createObjectURL(new Blob([text], { type: 'text/yaml;charset=utf-8' }));
    const a = document.createElement('a'); a.href = url; a.download = name; document.body.appendChild(a); a.click(); a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },

  async copy(text) {
    try { await navigator.clipboard.writeText(text); return true; } catch { return false; }
  },

  // The phone's own share sheet (Web Share) where there is one, else the link on the clipboard.
  // Answers 'shared', 'cancelled', 'copied' or 'failed'.
  async share(title, text, url) {
    const data = { title, text, url: new URL(url, document.baseURI).href };
    if (navigator.share && (!navigator.canShare || navigator.canShare(data))) {
      try { await navigator.share(data); return 'shared'; }
      catch (e) { if (e && e.name === 'AbortError') return 'cancelled'; }
    }
    return await window.dansen.copy(data.url) ? 'copied' : 'failed';
  },
  canShare() { return !!navigator.share; },
  online() { return navigator.onLine !== false; },

  // On a phone the menu scrolls sideways (Layout/AppHeader.razor): keep the page's own pill in view, clear of
  // the faded edge. After the next frame, when every menu link has its new class.
  revealActiveNav() {
    requestAnimationFrame(() => {
      const nav = document.querySelector('.main-nav');
      const active = nav && nav.querySelector('.nav-link.active');
      if (!active || nav.scrollWidth <= nav.clientWidth) return;
      const box = nav.getBoundingClientRect(), pill = active.getBoundingClientRect();
      if (pill.left < box.left) nav.scrollLeft -= box.left - pill.left + 8;
      else if (pill.right > box.right - 24) nav.scrollLeft += pill.right - box.right + 32;
    });
  },

  // One page view for GoatCounter (Services/AnalyticsService.cs), sent the way its count.js does, without
  // loading that script. Waits a moment so the page has set its own title; skips what count.js skips
  // (local addresses, frames, prerendering, the skipgc flag) and marks headless browsers as bots.
  count(endpoint, path, withReferrer) {
    let skip = false;
    try { skip = localStorage.getItem('skipgc') === 't'; } catch { }
    if (skip || window.top !== window || document.visibilityState === 'prerender'
      || /(^localhost$|^127\.|^10\.|^192\.168\.|^\[?::1\]?$)/.test(location.hostname)) return;
    const referrer = withReferrer ? document.referrer : '';
    setTimeout(() => {
      const data = { p: path, t: document.title, r: referrer, s: screen.width, b: navigator.webdriver ? 153 : 0,
        rnd: Math.random().toString(36).slice(2, 7) };
      const query = Object.entries(data).filter(([, v]) => v !== '' && v !== 0)
        .map(([k, v]) => encodeURIComponent(k) + '=' + encodeURIComponent(v)).join('&');
      try { navigator.sendBeacon(endpoint + '?' + query); } catch { }
    }, 800);
  },

  async readFile(input) {
    const file = input.files && input.files[0];
    if (!file) return null;
    if (file.size > 256 * 1024) return null;
    return await file.text();
  },
};
