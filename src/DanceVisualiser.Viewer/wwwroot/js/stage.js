// The dance floor: draws a timeline that the engine (DanceVisualiser.Choreography, running in WebAssembly)
// builds, and plays it. Time is in counts: count 1 of the first figure lands at t = 1.
//
// Sampling (foot, weight, pose) mirrors Choreography/Engine/Sampler.cs; keep both in step.
// The page (Components/Stage.razor) owns the controls; this module owns the clock, so a frame needs no
// call into .NET. It tells .NET when the count changes, when playing starts or stops, when it needs more
// timeline (a loop runs as long as it likes) and, in the editor, where the floor was clicked.

const D2R = Math.PI / 180;
const SOLE = [[-.014, .132], [.008, .13], [.03, .118], [.044, .094], [.048, .058], [.044, .018], [.037, -.03], [.036, -.075], [.03, -.112], [.012, -.13], [-.01, -.13], [-.028, -.114], [-.033, -.078], [-.028, -.04], [-.03, 0], [-.038, .05], [-.04, .09], [-.032, .118]];
const stages = new Set();

// ---- Keeping the screen on ---------------------------------------------------------------------
// While a floor plays the screen stays on (Screen Wake Lock), so a phone on the floor beside you does
// not go dark halfway through a figure. The browser lets go of the lock when the tab is hidden; it is
// asked for again when the tab comes back and a floor still plays. Without the API nothing changes.

let wakeLock = null, wakeAsking = false;
async function keepAwake() {
  const want = document.visibilityState === 'visible' && [...stages].some(s => s.playing);
  if (!('wakeLock' in navigator)) return;
  if (want && !wakeLock && !wakeAsking) {
    wakeAsking = true;
    try {
      wakeLock = await navigator.wakeLock.request('screen');
      wakeLock.addEventListener('release', () => { wakeLock = null; });
    } catch { /* refused (battery saver, no permission): the screen behaves as usual */ }
    wakeAsking = false;
    if (![...stages].some(s => s.playing)) keepAwake();
  } else if (!want && wakeLock) {
    const lock = wakeLock; wakeLock = null;
    lock.release().catch(() => { });
  }
}
document.addEventListener('visibilitychange', () => keepAwake());

// ---- Geometry and sampling ---------------------------------------------------------------------

export function rot(x, y, h) { const c = Math.cos(h * D2R), s = Math.sin(h * D2R); return [x * c + y * s, -x * s + y * c]; }
const ease = u => u * u * (3 - 2 * u);

function idx(m, t) { let lo = 0, hi = m.length - 1, i = -1; while (lo <= hi) { const k = (lo + hi) >> 1; if (m[k].t0 <= t) { i = k; lo = k + 1; } else hi = k - 1; } return i; }
function idxT(m, t) { let lo = 0, hi = m.length - 1, i = -1; while (lo <= hi) { const k = (lo + hi) >> 1; if (m[k].t <= t) { i = k; lo = k + 1; } else hi = k - 1; } return i; }

function at(ft, t) {
  const i = idx(ft.m, t);
  if (i < 0) return { x: ft.i.x, y: ft.i.y, a: ft.i.a, up: 0, half: false };
  const q = ft.m[i];
  if (t >= q.t1) return { x: q.x1, y: q.y1, a: q.a1, up: 0, half: q.half1 };
  const u = (t - q.t0) / (q.t1 - q.t0), e = ease(u);
  let x, y;
  if (q.vx !== undefined && q.vx !== null) { const s = 1 - e; x = s * s * q.x0 + 2 * s * e * q.vx + e * e * q.x1; y = s * s * q.y0 + 2 * s * e * q.vy + e * e * q.y1; }
  else { x = q.x0 + (q.x1 - q.x0) * e; y = q.y0 + (q.y1 - q.y0) * e; }
  const up = (q.kind === 'Step' || q.kind === 'Tap') ? Math.sin(Math.PI * u) : q.kind === 'Replace' ? .3 * Math.sin(Math.PI * u) : 0;
  return { x, y, a: q.a0 + (q.a1 - q.a0) * e, up, half: u < .5 ? q.half0 : q.half1 };
}

function atW(W, t) { const i = idx(W.m, t); if (i < 0) return W.i; const q = W.m[i]; if (t >= q.t1) return q.w1; return q.w0 + (q.w1 - q.w0) * ease((t - q.t0) / (q.t1 - q.t0)); }

/// Feet, weight and the balance point without the hip accents: where the balance point is held.
export function anchor(tl, role, t) {
  const D = tl.D[role], L = at(D.L, t), R = at(D.R, t), w = atW(D.W, t), ax = R.x + (L.x - R.x) * w, ay = R.y + (L.y - R.y) * w;
  // The balance point is its own track: following the weight (null), or held at a point (leaning on the partner).
  const val = v => v ? [v.x, v.y] : [ax, ay], i = idx(D.B, t);
  let hx = ax, hy = ay;
  if (i >= 0) {
    const q = D.B[i], b = val(q.to);
    if (t >= q.t1) { hx = b[0]; hy = b[1]; }
    else { const a = val(q.from), e = ease((t - q.t0) / (q.t1 - q.t0)); hx = a[0] + (b[0] - a[0]) * e; hy = a[1] + (b[1] - a[1]) * e; }
  }
  return { L, R, w, hx, hy, h: (L.a + R.a) / 2 };
}

export function pose(tl, role, t) {
  const D = tl.D[role], P = anchor(tl, role, t);
  let hx = P.hx, hy = P.hy;
  for (let k = Math.max(0, idxT(D.hips, t - .6)); k < D.hips.length; k++) {
    const p = D.hips[k], s = t - p.t; if (s <= -.6) break;
    if (s < .6) { const b = .5 + .5 * Math.cos(Math.PI * s / .6); hx += p.x * b; hy += p.y * b; }
  }
  return { ...P, hx, hy };
}

// ---- Timeline data from .NET -------------------------------------------------------------------

function dancer(left, right, weight) {
  return { L: { i: left, m: [] }, R: { i: right, m: [] }, W: { i: weight, m: [] }, B: [], taps: [], hips: [] };
}

export function newTimeline(start) {
  return {
    sep: start.separation, slot: start.slot, marks: start.marks || {},
    D: { lead: dancer(start.leadLeft, start.leadRight, start.leadWeight), follow: dancer(start.followLeft, start.followRight, start.followWeight) },
    segs: [], notes: new Map(), end: 0, cam: {},
  };
}

export function append(tl, chunk) {
  for (const role of ['lead', 'follow']) {
    const D = tl.D[role], c = chunk[role];
    D.L.m.push(...c.left); D.R.m.push(...c.right); D.W.m.push(...c.weight);
    D.B.push(...c.balance); D.taps.push(...c.taps); D.hips.push(...c.hips);
  }
  tl.segs.push(...chunk.segments);
  for (const [k, v] of Object.entries(chunk.notes || {})) tl.notes.set(+k, v);
  tl.end = chunk.end;
}

// ---- Camera ------------------------------------------------------------------------------------
// The camera looks at a per-count sample of the couple (the feet, not the swaying hips), smoothed over
// about a bar: the eight-count basic averages out, a figure that travels or turns (the cross body lead)
// moves it. Between counts a Catmull-Rom spline joins the samples.

function camRaw(tl, n, view) {
  const t = Math.max(.001, n), a = pose(tl, 'lead', t), b = pose(tl, 'follow', t);
  const ds = view === 'lead' ? [a] : view === 'follow' ? [b] : [a, b];
  let x = 0, y = 0; for (const p of ds) { x += p.L.x + p.R.x; y += p.L.y + p.R.y; }
  return [x / (2 * ds.length), y / (2 * ds.length), a.h];
}

function camKey(tl, n, view) {
  const K = tl.cam[view] || (tl.cam[view] = new Map()); let v = K.get(n); if (v) return v;
  let sx = 0, sy = 0, sh = 0, sw = 0, hw = 0;
  for (let j = -10; j <= 10; j++) {
    const r = camRaw(tl, Math.max(0, n + j), view), w = Math.exp(-j * j / 18), wh = Math.exp(-j * j / 12.5);
    sx += r[0] * w; sy += r[1] * w; sw += w; sh += r[2] * wh; hw += wh;
  }
  v = [sx / sw, sy / sw, sh / hw]; K.set(n, v); return v;
}

function camera(tl, t, o) {
  if (o.cam === 'fixed') return { x: 0, y: tl.sep / 2, h: 0 };
  const n = Math.floor(t), u = t - n, P = [n - 1, n, n + 1, n + 2].map(k => camKey(tl, Math.max(0, k), o.view));
  const cr = i => { const p0 = P[0][i], p1 = P[1][i], p2 = P[2][i], p3 = P[3][i]; return .5 * (2 * p1 + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u * u * u); };
  return { x: cr(0), y: cr(1), h: o.cam === 'rotate' ? cr(2) : 0 };
}

// ---- Drawing -----------------------------------------------------------------------------------

let C = {};
/// The theme's colours, as stage.js draws with them (the background, the grid, leader and follower).
export function colors() { if (!C.lead) readColors(); return C; }
export function readColors() {
  const s = getComputedStyle(document.documentElement), v = n => s.getPropertyValue(n).trim();
  C = { lead: v('--viz-1'), follow: v('--viz-5'), grid: v('--th-ink-faint'), bg: v('--th-base'), edge: v('--th-edge'), accent: v('--th-primary'), surface: v('--th-surface'), ink: v('--th-ink') };
}
new MutationObserver(() => { readColors(); for (const s of stages) s.redraw(); }).observe(document.documentElement, { attributes: true, attributeFilter: ['data-mode'] });

export function drawer(ctx, S, K) {
  const FS = Math.round(Math.max(10, Math.min(15, K * .05)));
  function sole(x, y, a, side, sc, oy) {
    const n = SOLE.length, p = SOLE.map(q => { const r = rot((side === 'L' ? -q[0] : q[0]) * sc, q[1] * sc, a), s = S(x + r[0], y + r[1]); return [s[0], s[1] + (oy || 0)]; });
    ctx.beginPath(); ctx.moveTo((p[n - 1][0] + p[0][0]) / 2, (p[n - 1][1] + p[0][1]) / 2);
    for (let i = 0; i < n; i++) { const q = p[(i + 1) % n]; ctx.quadraticCurveTo(p[i][0], p[i][1], (p[i][0] + q[0]) / 2, (p[i][1] + q[1]) / 2); }
    ctx.closePath();
  }
  function label(x, y, txt, col, al, oy) { const p = S(x, y); ctx.globalAlpha = al; ctx.fillStyle = col; ctx.font = `600 ${FS}px Inter, system-ui, sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(txt, p[0], p[1] + (oy || 0)); }
  function line(a, b) { ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.stroke(); }
  function grid(tl, cam, W, H) {
    const Rad = Math.hypot(W, H) / (2 * K) + .5; ctx.lineWidth = 1; ctx.strokeStyle = C.grid;
    for (let ax = 0; ax < 2; ax++) {
      const c0 = ax ? cam.y : cam.x;
      for (let g = Math.floor((c0 - Rad) / .5) * .5; g <= c0 + Rad; g += .5) {
        ctx.globalAlpha = Math.abs(g - Math.round(g)) < 1e-6 ? .28 : .1;
        line(ax ? S(cam.x - Rad, g) : S(g, cam.y - Rad), ax ? S(cam.x + Rad, g) : S(g, cam.y + Rad));
      }
    }
    if (tl.slot) {
      const a = S(-.2, cam.y - Rad), b = S(.2, cam.y - Rad), c = S(.2, cam.y + Rad), d = S(-.2, cam.y + Rad);
      ctx.globalAlpha = .06; ctx.fillStyle = C.grid; ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.lineTo(c[0], c[1]); ctx.lineTo(d[0], d[1]); ctx.fill();
    }
  }
  function trail(D, P, t, col, al, max, win) {
    for (const f of ['L', 'R']) {
      const m = D[f].m, cur = P[f]; let n = 0;
      for (let i = idx(m, t); i >= 0 && n < max; i--) {
        const q = m[i]; if (q.t1 > t) continue; if (t - q.t1 > win) break; if (q.kind !== 'Step' && q.kind !== 'Tap') continue;
        if (Math.hypot(q.x1 - cur.x, q.y1 - cur.y) < .03) continue; n++;
        const fade = 1 - (t - q.t1) / (win + 1);
        sole(q.x1, q.y1, q.a1, f, 1); ctx.globalAlpha = al * .1 * fade; ctx.fillStyle = col; ctx.fill();
        ctx.globalAlpha = al * .4 * fade; ctx.lineWidth = 1; ctx.strokeStyle = col; ctx.stroke();
        label(q.x1, q.y1, q.count, col, al * .7 * fade);
      }
    }
  }
  function ghost(D, t, col, al, ahead) {
    if (!ahead) return;
    const end = Math.floor(t) + ahead + 1e-6; ctx.setLineDash([5, 4]);
    for (const f of ['L', 'R']) {
      const m = D[f].m; let i = idx(m, t); if (i < 0 || m[i].t1 <= t) i++;
      for (; i < m.length; i++) {
        const q = m[i]; if (q.t1 > end) break; if (q.kind !== 'Step' && q.kind !== 'Tap') continue;
        const far = 1 - (Math.ceil(q.t1 - t - 1e-9) - 1) / (ahead + .5);
        sole(q.x1, q.y1, q.a1, f, 1); ctx.globalAlpha = al * .9 * far; ctx.lineWidth = 1.5; ctx.strokeStyle = col; ctx.stroke();
        label(q.x1, q.y1, q.count, col, al * far);
      }
    }
    ctx.setLineDash([]);
  }
  function person(D, P, t, col, al, hips) {
    if (hips) {
      const h = S(P.hx, P.hy); ctx.strokeStyle = col;
      for (const f of ['L', 'R']) { const ws = f === 'L' ? P.w : 1 - P.w; ctx.globalAlpha = al * (.15 + .5 * ws); ctx.lineWidth = 1 + 3 * ws; line(h, S(P[f].x, P[f].y)); }
    }
    for (const f of ['L', 'R']) {
      const F = P[f], ws = f === 'L' ? P.w : 1 - P.w, oy = -6 * F.up, sc = 1 + .08 * F.up;
      if (F.up > .02) { sole(F.x, F.y, F.a, f, 1); ctx.globalAlpha = al * .25 * F.up; ctx.fillStyle = C.grid; ctx.fill(); }
      if (F.half) {
        // On the ball: a dashed outline with only the ball filled; it carries no weight.
        sole(F.x, F.y, F.a, f, sc, oy); ctx.setLineDash([3, 3]); ctx.globalAlpha = al * .7; ctx.lineWidth = 1.2; ctx.strokeStyle = col; ctx.stroke(); ctx.setLineDash([]);
        ctx.save();
        const cq = [[-.08, -.005], [.08, -.005], [.08, .16], [-.08, .16]].map(([px, py]) => { const r = rot(px, py, F.a), s = S(F.x + r[0], F.y + r[1]); return [s[0], s[1] + oy]; });
        ctx.beginPath(); ctx.moveTo(cq[0][0], cq[0][1]); for (const p of cq.slice(1)) ctx.lineTo(p[0], p[1]); ctx.closePath(); ctx.clip();
        sole(F.x, F.y, F.a, f, sc, oy); ctx.globalAlpha = al * .55; ctx.fillStyle = col; ctx.fill(); ctx.globalAlpha = al; ctx.lineWidth = 1.6; ctx.stroke(); ctx.restore();
        const b = rot(0, .07, F.a); label(F.x + b[0], F.y + b[1], f, col, al, oy); continue;
      }
      sole(F.x, F.y, F.a, f, sc, oy); ctx.globalAlpha = al * (.12 + .88 * ws); ctx.fillStyle = col; ctx.fill(); ctx.globalAlpha = al; ctx.lineWidth = 1.6; ctx.strokeStyle = col; ctx.stroke();
      label(F.x, F.y, f, ws > .55 ? C.bg : col, al, oy);
    }
    if (hips) {
      const N = 28; ctx.beginPath();
      for (let i = 0; i <= N; i++) { const th = i / N * 2 * Math.PI, r = rot(.16 * Math.cos(th), .085 * Math.sin(th), P.h), p = S(P.hx + r[0], P.hy + r[1]); i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1]); }
      ctx.globalAlpha = al * .9; ctx.lineWidth = 2; ctx.strokeStyle = col; ctx.stroke();
      const a = rot(0, .14, P.h), b = rot(-.035, .08, P.h), c = rot(.035, .08, P.h), pa = S(P.hx + a[0], P.hy + a[1]), pb = S(P.hx + b[0], P.hy + b[1]), pc = S(P.hx + c[0], P.hy + c[1]);
      ctx.fillStyle = col; ctx.beginPath(); ctx.moveTo(pa[0], pa[1]); ctx.lineTo(pb[0], pb[1]); ctx.lineTo(pc[0], pc[1]); ctx.fill();
      const h = S(P.hx, P.hy); ctx.beginPath(); ctx.arc(h[0], h[1], Math.max(3, K * .018), 0, 2 * Math.PI); ctx.fill();
    }
    for (let i = D.taps.length - 1; i >= 0; i--) {
      const tp = D.taps[i]; if (tp.t > t) continue; const u = (t - tp.t) / .5; if (u > 1) break;
      const p = S(tp.x, tp.y); ctx.globalAlpha = al * (1 - u); ctx.lineWidth = 2; ctx.strokeStyle = col; ctx.beginPath(); ctx.arc(p[0], p[1], K * (.07 + .12 * u), 0, 2 * Math.PI); ctx.stroke();
    }
  }
  return { grid, trail, ghost, person, sole, label, line };
}

/// Draws one moment. Returns the transform, so a click can be turned back into floor coordinates.
function render(canvas, dpr, tl, t, o) {
  const W = canvas.clientWidth, H = canvas.clientHeight; if (!W || !H || !tl) return null;
  if (!C.lead) readColors();
  const ctx = canvas.getContext('2d'); ctx.setTransform(dpr, 0, 0, dpr, 0, 0); ctx.clearRect(0, 0, W, H);
  const K = Math.min(W, H) / (o.zoom || 1.9);
  const cam = o.camAt || camera(tl, t, o), c = Math.cos(cam.h * D2R), s = Math.sin(cam.h * D2R);
  const S = (x, y) => { const dx = x - cam.x, dy = y - cam.y; return [W / 2 + K * (dx * c - dy * s), H / 2 - K * (dx * s + dy * c)]; };
  const d = drawer(ctx, S, K);
  d.grid(tl, cam, W, H);
  const A = pose(tl, 'lead', t), B = pose(tl, 'follow', t), aL = o.view === 'follow' ? .18 : 1, aF = o.view === 'lead' ? .18 : 1;
  if (o.trail) { d.trail(tl.D.lead, A, t, C.lead, aL, o.tmax || 3, o.twin || 7); d.trail(tl.D.follow, B, t, C.follow, aF, o.tmax || 3, o.twin || 7); }
  d.ghost(tl.D.lead, t, C.lead, aL, o.ahead); d.ghost(tl.D.follow, t, C.follow, aF, o.ahead);
  const L = [tl.D.lead, A, t, C.lead, aL, o.hips], F = [tl.D.follow, B, t, C.follow, aF, o.hips];
  for (const args of o.view === 'lead' ? [F, L] : [L, F]) d.person(...args);
  ctx.globalAlpha = 1;
  return { W, H, K, cam, c, s };
}

export function fit(canvas, dpr) {
  const w = Math.round(canvas.clientWidth * dpr), h = Math.round(canvas.clientHeight * dpr);
  if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
}

// ---- Sound -------------------------------------------------------------------------------------

let audio = null;
function ensureAudio() {
  try { if (!audio) audio = new (window.AudioContext || window.webkitAudioContext)(); if (audio.state === 'suspended') audio.resume().catch(() => { }); }
  catch { audio = null; }
}
function click(T) {
  if (!audio) return;
  const c = (T - 1) % 8 + 1, o = audio.createOscillator(), g = audio.createGain(), now = audio.currentTime;
  o.frequency.value = c === 1 ? 1568 : (c === 4 || c === 8) ? 660 : 1046;
  g.gain.setValueAtTime(.0001, now); g.gain.exponentialRampToValueAtTime(c === 1 ? .35 : .18, now + .005); g.gain.exponentialRampToValueAtTime(.0001, now + .07);
  o.connect(g).connect(audio.destination); o.start(now); o.stop(now + .08);
}

// ---- The player --------------------------------------------------------------------------------

class Stage {
  constructor(canvas, counts, dotnet, options) {
    this.canvas = canvas; this.counts = counts; this.dotnet = dotnet;
    this.o = { speed: .5, bpm: 120, view: 'both', cam: 'follow', ahead: 1, trail: true, hips: true, step: false, metro: false, pick: false, ...options };
    this.t = .001; this.playing = false; this.lastTs = 0; this.lastT = -1; this.tl = null; this.asking = false; this.dpr = 1;
    this.visible = true; this.disposed = false; this.view = null;
    this.ro = new ResizeObserver(() => { this.dpr = Math.min(2, window.devicePixelRatio || 1); fit(canvas, this.dpr); this.redraw(); });
    this.ro.observe(canvas);
    this.io = new IntersectionObserver(es => { this.visible = es[0].isIntersecting; }); this.io.observe(canvas);
    this.onKey = e => this.key(e); document.addEventListener('keydown', this.onKey);
    this.onClick = e => this.pickAt(e); canvas.addEventListener('click', this.onClick);
    this.frame = ts => this.tick(ts);
    stages.add(this);
    requestAnimationFrame(this.frame);
  }

  load(start, chunk, keepTime) {
    const tl = newTimeline(JSON.parse(start)); append(tl, JSON.parse(chunk));
    this.tl = tl; if (!keepTime) this.t = .001; this.lastT = -1; this.asking = false;
    this.redraw();
  }

  // A piece asked for by .NET (to jump ahead): it follows any piece already on its way.
  extend(chunk) {
    const tl = this.tl;
    const add = () => { if (this.tl === tl && chunk) append(tl, JSON.parse(chunk)); this.redraw(); };
    if (this.asking && this.coming) return this.coming.then(add);
    add();
  }

  set(options) {
    this.o = { ...this.o, ...options };
    if (this.o.metro) ensureAudio();
    this.canvas.style.cursor = this.o.pick ? 'crosshair' : '';
    this.redraw();
  }

  play() { if (this.playing) return; if (this.o.metro) ensureAudio(); this.playing = true; this.lastTs = 0; this.notifyPlaying(); }
  pause() { if (!this.playing) return; this.playing = false; this.notifyPlaying(); }
  toggle() { this.playing ? this.pause() : this.play(); }
  next() { this.pause(); this.t = Math.floor(this.t) + 1; this.redraw(); }
  prev() { this.pause(); this.t = Math.ceil(this.t - 1e-9) - 1; if (this.t < 1) this.t = .001; this.redraw(); }
  seek(t) { this.t = Math.max(.001, t); this.lastT = -1; this.redraw(); }
  restart() { this.seek(.001); }
  isPlaying() { return this.playing; }

  notifyPlaying() { keepAwake(); this.dotnet.invokeMethodAsync('OnPlaying', this.playing).catch(() => { }); }

  key(e) {
    if (!this.visible || this.o.pick || this.disposed) return;
    const tag = e.target.tagName;
    if (e.target.closest && e.target.closest('dialog[open]')) return;
    if (tag === 'INPUT' || tag === 'SELECT' || tag === 'TEXTAREA' || e.target.isContentEditable || e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.key === ' ' && tag !== 'BUTTON' && tag !== 'A') { e.preventDefault(); this.toggle(); }
    else if (e.key === 'ArrowLeft') { e.preventDefault(); this.prev(); }
    else if (e.key === 'ArrowRight') { e.preventDefault(); this.next(); }
  }

  pickAt(e) {
    if (!this.o.pick || !this.view) return;
    const r = this.canvas.getBoundingClientRect(), v = this.view;
    const u = (e.clientX - r.left - v.W / 2) / v.K, w = -(e.clientY - r.top - v.H / 2) / v.K;
    const dx = u * v.c + w * v.s, dy = -u * v.s + w * v.c;
    this.dotnet.invokeMethodAsync('OnPick', v.cam.x + dx, v.cam.y + dy).catch(() => { });
  }

  tick(ts) {
    if (this.disposed) return;
    const dt = this.lastTs ? Math.min(.1, (ts - this.lastTs) / 1000) : 0; this.lastTs = ts;
    if (this.tl && this.playing) {
      let nt = this.t + dt * this.o.bpm / 60 * this.o.speed;
      const f0 = Math.floor(this.t), f1 = Math.floor(nt);
      if (f1 > f0) { if (this.o.metro) click(f1); if (this.o.step) { nt = f1; this.playing = false; this.notifyPlaying(); } }
      this.t = nt;
    }
    if (this.tl && this.t + 16 > this.tl.end && !this.asking) this.more();
    if (this.tl && (this.playing || this.dirty)) this.draw();
    requestAnimationFrame(this.frame);
  }

  more() {
    this.asking = true;
    const tl = this.tl;
    this.coming = this.dotnet.invokeMethodAsync('More', this.t + 40).then(json => {
      if (this.tl === tl && json) append(tl, JSON.parse(json));
      this.asking = false;
    }).catch(() => { this.asking = false; });
  }

  redraw() { this.dirty = true; }

  draw() {
    this.dirty = false;
    fit(this.canvas, this.dpr);
    // Never sample past the timeline: if more has not arrived yet, wait at its end.
    if (this.t > this.tl.end - .01) this.t = this.tl.end - .01;
    this.view = render(this.canvas, this.dpr, this.tl, this.t, this.o);
    const T = Math.max(1, Math.ceil(this.t - 1e-9)), c = (T - 1) % 8 + 1, u = Math.min(1, Math.max(0, this.t - (T - 1)));
    if (T !== this.lastT) {
      this.lastT = T;
      if (this.counts) for (const bar of this.counts.querySelectorAll('i')) bar.style.width = '0';
      this.dotnet.invokeMethodAsync('OnCount', T).catch(() => { });
    }
    const bar = this.counts && this.counts.children[c - 1] && this.counts.children[c - 1].querySelector('i');
    if (bar) bar.style.width = (u * 100) + '%';
  }

  dispose() {
    this.disposed = true; this.playing = false;
    this.ro.disconnect(); this.io.disconnect();
    document.removeEventListener('keydown', this.onKey); this.canvas.removeEventListener('click', this.onClick);
    stages.delete(this);
    keepAwake();
  }
}

export function create(canvas, counts, dotnet, options) {
  return new Stage(canvas, counts, dotnet, options || {});
}

export function prefersReducedMotion() {
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

/// A figure's footprint pattern after one pass of eight counts, framed to fit: the cards in the overview.
export function renderStatic(canvas, start, chunk) {
  const tl = newTimeline(JSON.parse(start)); append(tl, JSON.parse(chunk));
  const draw = () => {
    const dpr = Math.min(2, window.devicePixelRatio || 1); fit(canvas, dpr);
    let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9;
    for (const r of ['lead', 'follow']) for (const g of ['L', 'R']) for (const q of tl.D[r][g].m) {
      if (q.t1 > 8.01) continue;
      for (const [x, y] of [[q.x0, q.y0], [q.x1, q.y1]]) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); }
    }
    const W = canvas.clientWidth, H = canvas.clientHeight, m = Math.min(W, H);
    const span = Math.max((x1 - x0 + .4) * m / W, (y1 - y0 + .45) * m / H, .9);
    render(canvas, dpr, tl, Math.min(8, tl.end - .01), { view: 'both', ahead: 0, hips: false, trail: true, tmax: 4, twin: 9, zoom: span, camAt: { x: (x0 + x1) / 2, y: (y0 + y1) / 2, h: 0 } });
  };
  draw();
  const ro = new ResizeObserver(draw); ro.observe(canvas);
  const mo = new MutationObserver(draw); mo.observe(document.documentElement, { attributes: true, attributeFilter: ['data-mode'] });
  return { dispose() { ro.disconnect(); mo.disconnect(); } };
}
