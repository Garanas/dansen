// Small helpers the app calls from .NET (IJSRuntime): storage, light or dark, sharing.
window.koken = {
  // What the browser will not store (a private window, a full disk) is kept here until the page closes.
  memory: {},
  getItem(key) {
    if (key in koken.memory) return koken.memory[key];
    try { return localStorage.getItem(key); } catch { return null; }
  },
  setItem(key, value) {
    try { localStorage.setItem(key, value); delete koken.memory[key]; } catch { koken.memory[key] = value; }
  },
  // Another tab changed what is stored.
  onStored(key, target) {
    addEventListener('storage', e => { if (e.key === key || e.key === null) target.invokeMethodAsync('Reload'); });
  },
  // Asks the browser not to clear this site's storage when the disk fills up.
  persist() { navigator.storage?.persist?.().catch(() => { }); },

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
  openDialog(id) {
    const dialog = document.getElementById(id);
    dialog.onclick = e => { if (e.target === dialog) dialog.close(); };   // beside it
    dialog.showModal();
  },
  closeDialog(id) { document.getElementById(id)?.close(); },
  focus(id) { document.getElementById(id)?.focus(); },
};
