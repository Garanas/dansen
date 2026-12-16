// Which site's accent is shown: kept in localStorage and applied before the first paint. A page design in a frame is
// this same app, so it hears of a change through the storage event.
(function () {
  const key = 'huisstijl.site';
  const saved = () => { try { return localStorage.getItem(key) || 'dansen'; } catch { return 'dansen'; } };
  const listeners = [];
  const show = () => document.documentElement.setAttribute('data-site', saved());
  window.huisstijl = {
    site: saved,
    setSite(site) { try { localStorage.setItem(key, site); } catch { } show(); },
    onSite(dotnet) { listeners.push(dotnet); },
    async copy(text) { try { await navigator.clipboard.writeText(text); return true; } catch { return false; } },

    // Shows a frame of a given width in the room there is: smaller when it does not fit, never larger.
    fit(box, width, height) {
      const frame = box.querySelector('iframe');
      const size = () => {
        const scale = Math.min(1, box.clientWidth / width);
        frame.style.width = width + 'px';
        frame.style.height = height / scale + 'px';
        frame.style.transform = scale < 1 ? `scale(${scale})` : '';
        box.style.height = height + 'px';
      };
      box._fit?.disconnect();
      box._fit = new ResizeObserver(size);
      box._fit.observe(box);
      size();
    },
  };
  addEventListener('storage', e => { if (e.key === key) { show(); listeners.forEach(l => l.invokeMethodAsync('SiteChanged', saved())); } });
  show();
})();
