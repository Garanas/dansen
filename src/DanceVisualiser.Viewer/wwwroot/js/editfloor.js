// The editor's floor: one count of a figure, standing still, with handles. Drag a foot to where it lands
// on this count, the knob in front of it to turn it, the diamond to hold the balance point and the small
// circles for the curve of a step and the hip accent. It draws with stage.js and samples the same
// timeline (variation 0), at the end of the chosen count.
//
// .NET (Components/EditFloor.razor) sends the timeline and a scene: which count, which dancer and foot are
// selected and what they do. This module reports back in floor metres: OnSelect, OnFloorEdit, OnFloorKey.
// While a handle is dragged it draws the handle itself; the new scene arrives after the release.

import { rot, anchor, newTimeline, append, drawer, fit, colors, readColors } from './stage.js';

const D2R = Math.PI / 180, R2D = 180 / Math.PI;
const SNAP_ANGLE = 15, KNOB = .24, HIT = 14;

class EditFloor {
  constructor(canvas, dotnet) {
    this.canvas = canvas; this.dotnet = dotnet; this.tl = null; this.scene = null;
    this.view = null; this.box = null; this.fitKey = null; this.drag = null; this.hover = null; this.pending = null;
    this.dpr = Math.min(2, window.devicePixelRatio || 1);
    this.ro = new ResizeObserver(() => { this.dpr = Math.min(2, window.devicePixelRatio || 1); this.draw(); });
    this.ro.observe(canvas);
    this.mo = new MutationObserver(() => { readColors(); this.draw(); });
    this.mo.observe(document.documentElement, { attributes: true, attributeFilter: ['data-mode'] });
    this.on = {
      down: e => this.down(e), move: e => this.move(e), up: e => this.up(e), leave: () => { this.hover = null; this.cursor(); this.draw(); },
      key: e => this.key(e),
    };
    canvas.addEventListener('pointerdown', this.on.down);
    canvas.addEventListener('pointermove', this.on.move);
    canvas.addEventListener('pointerup', this.on.up);
    canvas.addEventListener('pointercancel', this.on.up);
    canvas.addEventListener('pointerleave', this.on.leave);
    canvas.addEventListener('keydown', this.on.key);
  }

  /// A new timeline (after an edit) and the scene to show; start is null when only the scene changed.
  show(start, chunk, scene) {
    if (start) { const tl = newTimeline(JSON.parse(start)); append(tl, JSON.parse(chunk)); this.tl = tl; }
    this.scene = JSON.parse(scene);
    this.pending = null;
    if (this.scene.fit !== this.fitKey || !this.box || !this.contains(this.bounds())) { this.fitKey = this.scene.fit; this.box = this.frame(this.bounds()); }
    this.cursor();
    this.draw();
  }

  // ---- Framing -----------------------------------------------------------------------------------

  bounds() {
    let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9;
    const add = (x, y) => { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); };
    for (const r of ['lead', 'follow']) {
      const D = this.tl.D[r];
      for (const g of ['L', 'R']) {
        add(D[g].i.x, D[g].i.y);
        for (const q of D[g].m) { if (q.t1 > 8.01) continue; add(q.x1, q.y1); if (q.vx != null) add(q.vx, q.vy); }
      }
      for (const b of D.B) if (b.to && b.t1 <= 8.01) add(b.to.x, b.to.y);
    }
    return { x0, x1, y0, y1 };
  }

  /// A view around the figure with room for the knobs, at least a metre and a half across.
  frame(b) {
    const m = .32, cx = (b.x0 + b.x1) / 2, cy = (b.y0 + b.y1) / 2;
    return { cx, cy, w: Math.max(1.3, b.x1 - b.x0 + 2 * m), h: Math.max(1.3, b.y1 - b.y0 + 2 * m) };
  }

  contains(b) {
    const v = this.box, pad = .38;   // room for half a foot and its knob
    return b.x0 >= v.cx - v.w / 2 + pad && b.x1 <= v.cx + v.w / 2 - pad && b.y0 >= v.cy - v.h / 2 + pad && b.y1 <= v.cy + v.h / 2 - pad;
  }

  // ---- Where things are --------------------------------------------------------------------------

  /// Floor to screen and back, for the box framed in the canvas.
  transform() {
    const W = this.canvas.clientWidth, H = this.canvas.clientHeight, b = this.box;
    const K = Math.min(W / b.w, H / b.h);
    return {
      W, H, K,
      S: (x, y) => [W / 2 + K * (x - b.cx), H / 2 - K * (y - b.cy)],
      F: (px, py) => [b.cx + (px - W / 2) / K, b.cy - (py - H / 2) / K],
    };
  }

  /// The selected dancer at the end of the count, with the positions of the handles.
  handles() {
    const s = this.scene, t = s.count, P = anchor(this.tl, s.role, t), f = P[s.foot];
    const k = rot(0, KNOB, f.a), h = {
      foot: [f.x, f.y], angle: f.a,
      knob: s.editable && s.feet[s.foot].turn ? [f.x + k[0], f.y + k[1]] : null,
      via: s.editable && s.feet[s.foot].via ? s.feet[s.foot].via : null,
      balance: s.editable ? [P.hx, P.hy] : null,
      hip: s.editable && s.hip ? [P.hx + s.hip[0], P.hy + s.hip[1]] : null,
    };
    if (this.pending) h[this.pending.what] = this.pending.at;
    if (this.drag && this.drag.moved) h[this.drag.what] = this.drag.at;
    return h;
  }

  /// What is under the pointer: a handle of the selected foot first, then any foot.
  hit(px, py) {
    if (!this.tl || !this.scene) return null;
    const T = this.transform(), h = this.handles(), near = (p, r) => p && Math.hypot(T.S(...p)[0] - px, T.S(...p)[1] - py) < r;
    const mine = what => ({ what, role: this.scene.role, foot: this.scene.foot });
    for (const what of ['knob', 'via', 'hip']) if (near(h[what], HIT)) return mine(what);
    // The balance point often sits on the foot that carries the weight: only its middle beats the foot.
    if (near(h.balance, 7)) return mine('balance');
    const [x, y] = T.F(px, py), order = this.scene.role === 'lead' ? ['lead', 'follow'] : ['follow', 'lead'];
    for (const role of order) {
      const P = anchor(this.tl, role, this.scene.count);
      for (const foot of ['L', 'R']) {
        const F = P[foot], [u, v] = rot(x - F.x, y - F.y, -F.a);
        if (Math.abs(u) < .055 && Math.abs(v) < .15) return { what: 'foot', role, foot };
      }
    }
    return near(h.balance, HIT) ? mine('balance') : null;
  }

  // ---- Dancer frame (for the numbers shown while dragging) ---------------------------------------

  local(x, y) { return this.scene.role === 'lead' ? [x, y] : [-x, this.tl.sep - y]; }
  floor(x, y) { return this.scene.role === 'lead' ? [x, y] : [-x, this.tl.sep - y]; }

  /// Snaps a floor point to whole centimetres in the dancer's own frame.
  snap(x, y) { const [u, v] = this.local(x, y); return this.floor(Math.round(u * 100) / 100, Math.round(v * 100) / 100); }

  // ---- Pointer -----------------------------------------------------------------------------------

  point(e) { const r = this.canvas.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; }

  down(e) {
    if (e.button !== 0 || !this.scene) return;
    const [px, py] = this.point(e), hit = this.hit(px, py);
    this.canvas.focus({ preventScroll: true });
    if (!hit) return;
    const s = this.scene, mine = hit.role === s.role && hit.foot === s.foot;
    if (hit.what === 'foot' && !mine) {
      this.dotnet.invokeMethodAsync('OnSelect', hit.role, hit.foot).catch(() => { });
      if (hit.role !== s.role || !s.editable) return;
    }
    if (!s.editable && hit.what === 'foot') return;
    const what = hit.what === 'foot' ? 'foot' : hit.what, h = this.handles();
    this.drag = { what, foot: hit.foot, x0: px, y0: py, moved: false, at: h[what], angle: h.angle, raw: null };
    this.canvas.setPointerCapture(e.pointerId);
    e.preventDefault();
  }

  move(e) {
    const [px, py] = this.point(e), d = this.drag;
    if (!d) { const hit = this.hit(px, py); const k = hit ? hit.what + hit.role + hit.foot : null; if (k !== this.hover) { this.hover = k; this.hoverHit = hit; this.cursor(); this.draw(); } return; }
    if (!d.moved && Math.hypot(px - d.x0, py - d.y0) < 4) return;
    if (d.foot !== this.scene.foot) return;   // a click on the other foot selects it; .NET has not answered yet
    d.moved = true;
    const T = this.transform(), [x, y] = T.F(px, py);
    if (d.what === 'knob') {
      const h = this.handles(), [fx, fy] = h.foot, raw = Math.atan2(x - fx, y - fy) * R2D;
      if (d.raw === null) d.raw = d.angle;   // the knob sits on the foot's heading: start from there
      let delta = raw - d.raw; delta -= 360 * Math.round(delta / 360); d.raw = raw; d.angle += delta;
      const a = e.shiftKey ? Math.round(d.angle) : Math.round(d.angle / SNAP_ANGLE) * SNAP_ANGLE, k = rot(0, KNOB, a);
      d.snapped = a; d.at = [fx + k[0], fy + k[1]];
    } else if (d.what === 'hip') {
      d.at = [x, y];
    } else {
      d.at = this.snap(x, y);
    }
    this.cursor(); this.draw();
  }

  up(e) {
    const d = this.drag; this.drag = null;
    if (this.canvas.hasPointerCapture && this.canvas.hasPointerCapture(e.pointerId)) this.canvas.releasePointerCapture(e.pointerId);
    if (!d || !d.moved) { this.cursor(); this.draw(); return; }
    if (d.what === 'knob') {
      this.pending = { what: 'knob', at: d.at };
      this.emit('angle', d.snapped, 0);
    } else {
      const what = d.what === 'foot' ? 'to' : d.what;
      let [x, y] = d.at;
      if (d.what === 'hip') { const h = this.handles(); x -= h.balance[0]; y -= h.balance[1]; }
      this.pending = { what: d.what, at: d.at };
      this.emit(what, x, y);
    }
    this.cursor(); this.draw();
  }

  emit(what, x, y) { this.dotnet.invokeMethodAsync('OnFloorEdit', what, x, y).catch(() => { }); }

  cursor() {
    const c = this.canvas;
    if (this.drag && this.drag.moved) c.style.cursor = 'grabbing';
    else if (this.hoverHit && this.hover) c.style.cursor = this.hoverHit.what === 'balance' ? 'move' : this.hoverHit.role === this.scene?.role && this.scene?.editable ? 'grab' : 'pointer';
    else c.style.cursor = '';
  }

  // ---- Keys --------------------------------------------------------------------------------------

  key(e) {
    if (!this.scene || e.ctrlKey || e.metaKey || e.altKey) return;
    const s = this.scene, step = e.shiftKey ? .05 : .01, arrows = { ArrowLeft: [-step, 0], ArrowRight: [step, 0], ArrowUp: [0, step], ArrowDown: [0, -step] };
    let handled = true;
    if (arrows[e.key] && s.editable) {
      const h = this.handles(), [x, y] = this.snap(h.foot[0] + arrows[e.key][0], h.foot[1] + arrows[e.key][1]);
      this.emit('to', x, y);
    } else if ((e.key === 'q' || e.key === 'e') && s.editable && s.feet[s.foot].turn) {
      this.emit('angle', Math.round((this.handles().angle + (e.key === 'q' ? -SNAP_ANGLE : SNAP_ANGLE)) / SNAP_ANGLE) * SNAP_ANGLE, 0);
    } else if (/^[1-8]$/.test(e.key) || e.key === 'Delete' || e.key === 'Backspace') {
      this.dotnet.invokeMethodAsync('OnFloorKey', e.key).catch(() => { });
    } else handled = false;
    if (handled) { e.preventDefault(); e.stopPropagation(); }
  }

  // ---- Drawing -----------------------------------------------------------------------------------

  draw() {
    const canvas = this.canvas, W = canvas.clientWidth, H = canvas.clientHeight;
    if (!W || !H || !this.tl || !this.scene || !this.box) return;
    fit(canvas, this.dpr);
    const C = colors(), ctx = canvas.getContext('2d'); ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0); ctx.clearRect(0, 0, W, H);
    const T = this.transform(), S = T.S, d = drawer(ctx, S, T.K), s = this.scene, t = s.count, tl = this.tl;
    d.grid(tl, { x: this.box.cx, y: this.box.cy }, W, H);

    const col = { lead: C.lead, follow: C.follow }, other = s.role === 'lead' ? 'follow' : 'lead';
    const A = { lead: anchor(tl, 'lead', t), follow: anchor(tl, 'follow', t) }, B = { lead: anchor(tl, 'lead', t - 1), follow: anchor(tl, 'follow', t - 1) };
    const alpha = { [s.role]: 1, [other]: .3 };

    // Earlier landings of this figure, faint, with their counts.
    for (const r of ['lead', 'follow']) d.trail(tl.D[r], A[r], t, col[r], alpha[r] * .8, 8, 8);

    // Where each foot came from on this count, and its path.
    for (const r of [other, s.role]) {
      for (const f of ['L', 'R']) {
        const a = B[r][f], m = this.moveOn(r, f, t);
        if (!m || Math.hypot(a.x - m.x1, a.y - m.y1) < .01) continue;
        d.sole(a.x, a.y, a.a, f, 1); ctx.setLineDash([3, 4]); ctx.globalAlpha = alpha[r] * .6; ctx.lineWidth = 1.2; ctx.strokeStyle = col[r]; ctx.stroke();
        ctx.beginPath(); const p0 = S(a.x, a.y), p1 = S(m.x1, m.y1);
        ctx.moveTo(p0[0], p0[1]);
        if (m.vx != null) { const c = S(m.vx, m.vy); ctx.quadraticCurveTo(c[0], c[1], p1[0], p1[1]); } else ctx.lineTo(p1[0], p1[1]);
        ctx.globalAlpha = alpha[r] * .7; ctx.lineWidth = 1.5; ctx.stroke(); ctx.setLineDash([]);
      }
    }

    // The dancers, the one being edited on top.
    for (const r of [other, s.role]) d.person(tl.D[r], A[r], t, col[r], alpha[r], true);

    // While dragging a foot: the foot at its new place.
    const h = this.handles(), c = col[s.role];
    if (this.drag && this.drag.moved && this.drag.what === 'foot') {
      d.sole(h.foot[0], h.foot[1], h.angle, s.foot, 1); ctx.globalAlpha = .35; ctx.fillStyle = c; ctx.fill(); ctx.globalAlpha = 1; ctx.lineWidth = 2; ctx.strokeStyle = c; ctx.stroke();
    }

    // The selected foot: a ring around it.
    const fx = h.foot[0], fy = h.foot[1];
    d.sole(fx, fy, h.angle, s.foot, 1.25); ctx.globalAlpha = .9; ctx.lineWidth = 2; ctx.strokeStyle = C.accent; ctx.setLineDash([]); ctx.stroke();
    if (this.hoverHit && this.hoverHit.what === 'foot' && !(this.hoverHit.role === s.role && this.hoverHit.foot === s.foot)) {
      const P = A[this.hoverHit.role][this.hoverHit.foot]; d.sole(P.x, P.y, P.a, this.hoverHit.foot, 1.2); ctx.globalAlpha = .5; ctx.lineWidth = 1.5; ctx.strokeStyle = C.accent; ctx.stroke();
    }

    const dot = (p, r, fill, ring) => { const q = S(p[0], p[1]); ctx.globalAlpha = 1; ctx.beginPath(); ctx.arc(q[0], q[1], r, 0, 2 * Math.PI); ctx.fillStyle = fill; ctx.fill(); ctx.lineWidth = 2; ctx.strokeStyle = ring; ctx.stroke(); };
    const link = (a, b) => { const p = S(a[0], a[1]), q = S(b[0], b[1]); ctx.globalAlpha = .7; ctx.lineWidth = 1.5; ctx.strokeStyle = C.accent; ctx.setLineDash([4, 3]); d.line(p, q); ctx.setLineDash([]); };
    const big = this.hover && this.hoverHit && this.hoverHit.role === s.role ? this.hoverHit.what : null;

    if (h.knob) { link([fx, fy], h.knob); dot(h.knob, big === 'knob' ? 9 : 7, C.surface, C.accent); }
    if (h.via) { const b = B[s.role][s.foot]; link([b.x, b.y], h.via); link(h.via, [fx, fy]); dot(h.via, big === 'via' ? 8 : 6, C.surface, c); }
    if (h.balance) {
      const q = S(h.balance[0], h.balance[1]), r = big === 'balance' ? 10 : 8;
      if (h.hip) { link(h.balance, h.hip); dot(h.hip, big === 'hip' ? 7 : 5, c, C.surface); }
      ctx.globalAlpha = 1; ctx.beginPath(); ctx.moveTo(q[0], q[1] - r); ctx.lineTo(q[0] + r, q[1]); ctx.lineTo(q[0], q[1] + r); ctx.lineTo(q[0] - r, q[1]); ctx.closePath();
      ctx.fillStyle = s.held ? C.accent : C.surface; ctx.fill(); ctx.lineWidth = 2; ctx.strokeStyle = C.accent; ctx.stroke();
    }

    // The numbers while dragging, in the dancer's own frame.
    const dr = this.drag;
    if (dr && dr.moved) {
      let txt;
      if (dr.what === 'knob') txt = `${fmt(s.role === 'lead' ? dr.snapped : dr.snapped - 180, 0)}°`;
      else if (dr.what === 'hip') { const [u, v] = [dr.at[0] - h.balance[0], dr.at[1] - h.balance[1]]; txt = `heup ${fmt(s.role === 'lead' ? u : -u)} · ${fmt(s.role === 'lead' ? v : -v)}`; }
      else { const [u, v] = this.local(dr.at[0], dr.at[1]); txt = `x ${fmt(u)} · y ${fmt(v)}`; }
      const p = S(dr.at[0], dr.at[1]);
      ctx.font = '600 12px Inter, system-ui, sans-serif'; const w = ctx.measureText(txt).width + 14;
      const bx = Math.min(W - w - 4, Math.max(4, p[0] + 14)), by = Math.max(4, p[1] - 34);
      ctx.globalAlpha = .95; ctx.fillStyle = C.ink; roundRect(ctx, bx, by, w, 22, 11); ctx.fill();
      ctx.globalAlpha = 1; ctx.fillStyle = C.bg; ctx.textAlign = 'left'; ctx.textBaseline = 'middle'; ctx.fillText(txt, bx + 7, by + 11);
    }
    ctx.globalAlpha = 1;
  }

  /// The move of a foot that lands on this count, if any.
  moveOn(role, foot, t) {
    for (const q of this.tl.D[role][foot].m) if (Math.abs(q.t1 - t) < 1e-6) return q;
    return null;
  }

  dispose() {
    this.ro.disconnect(); this.mo.disconnect();
    const c = this.canvas, o = this.on;
    c.removeEventListener('pointerdown', o.down); c.removeEventListener('pointermove', o.move); c.removeEventListener('pointerup', o.up);
    c.removeEventListener('pointercancel', o.up); c.removeEventListener('pointerleave', o.leave); c.removeEventListener('keydown', o.key);
  }
}

function fmt(n, digits = 2) { return (Math.round(n * 10 ** digits) / 10 ** digits).toFixed(digits).replace('.', ',').replace('-', '−'); }

function roundRect(ctx, x, y, w, h, r) { ctx.beginPath(); ctx.moveTo(x + r, y); ctx.arcTo(x + w, y, x + w, y + h, r); ctx.arcTo(x + w, y + h, x, y + h, r); ctx.arcTo(x, y + h, x, y, r); ctx.arcTo(x, y, x + w, y, r); ctx.closePath(); }

export function create(canvas, dotnet) {
  return new EditFloor(canvas, dotnet);
}
