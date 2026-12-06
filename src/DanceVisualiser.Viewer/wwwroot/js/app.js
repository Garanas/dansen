// Small helpers the app calls from .NET (IJSRuntime): storage, light or dark, files and the clipboard.
window.dansen = {
  getItem(key) { try { return localStorage.getItem(key); } catch { return null; } },
  setItem(key, value) { try { localStorage.setItem(key, value); } catch { } },
  removeItem(key) { try { localStorage.removeItem(key); } catch { } },

  // Keep in step with the pre-boot script in index.html. "auto" follows the system setting.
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

  download(name, text) {
    const url = URL.createObjectURL(new Blob([text], { type: 'text/yaml;charset=utf-8' }));
    const a = document.createElement('a'); a.href = url; a.download = name; document.body.appendChild(a); a.click(); a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },

  async copy(text) {
    try { await navigator.clipboard.writeText(text); return true; } catch { return false; }
  },

  async readFile(input) {
    const file = input.files && input.files[0];
    if (!file) return null;
    if (file.size > 256 * 1024) return null;
    return await file.text();
  },
};
