// What the shared components ask of the browser.
window.sitesUi = {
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

  // To the part of the page the address names (#chapter): the browser looked for it before the page was drawn.
  toHash() {
    const part = location.hash && document.getElementById(decodeURIComponent(location.hash.slice(1)));
    if (part) requestAnimationFrame(() => part.scrollIntoView({ behavior: 'instant' }));
  },

  // On a phone a row of links scrolls sideways (the menu, tabs): keep the current one in view, clear of the faded
  // edge. After the next frame, when every link has its new class.
  reveal(row) {
    requestAnimationFrame(() => {
      const active = row && row.querySelector('.active, .on');
      if (!active || row.scrollWidth <= row.clientWidth) return;
      const box = row.getBoundingClientRect(), item = active.getBoundingClientRect();
      if (item.left < box.left) row.scrollLeft -= box.left - item.left + 8;
      else if (item.right > box.right - 24) row.scrollLeft += item.right - box.right + 32;
    });
  },
};
