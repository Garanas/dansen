// Maps of the places where I dance: Leaflet (wwwroot/lib/leaflet, loaded on the first map) with
// OpenStreetMap tiles. .NET passes the points as JSON (MapPoint.Json) and hears back through Picked.
// The markers use the site's colours (--th-primary) and follow the light/dark switch.

let loading = null;

function load() {
  if (window.L) return Promise.resolve(window.L);
  return loading ??= new Promise((resolve, reject) => {
    const css = document.createElement('link');
    css.rel = 'stylesheet';
    css.href = 'lib/leaflet/leaflet.css';
    document.head.appendChild(css);
    const script = document.createElement('script');
    script.src = 'lib/leaflet/leaflet.js';
    script.onload = () => resolve(window.L);
    script.onerror = () => { loading = null; reject(new Error('Leaflet kon niet geladen worden.')); };
    document.head.appendChild(script);
  });
}

const css = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
const netherlands = [52.2, 5.3];

function baseMap(L, el, options) {
  const map = L.map(el, { scrollWheelZoom: false, ...options });
  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19,
    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
  }).addTo(map);
  // Wheel zoom only after a click in the map, so scrolling the page does not get stuck in it.
  map.once('focus', () => map.scrollWheelZoom.enable());
  return map;
}

function dot(L, lat, lng) {
  return L.circleMarker([lat, lng], { radius: 9, weight: 3, color: css('--th-surface'), fillColor: css('--th-primary'), fillOpacity: 1 });
}

// A popup built from nodes, not HTML: names and titles come from the database.
function popup(p) {
  const box = document.createElement('div');
  box.className = 'map-popup';
  const name = document.createElement('b');
  name.textContent = p.name;
  box.appendChild(name);
  if (p.sub) {
    const sub = document.createElement('span');
    sub.textContent = p.sub;
    box.appendChild(sub);
  }
  for (const link of p.links ?? []) {
    const a = document.createElement('a');
    a.href = link.href;
    a.textContent = link.text;
    box.appendChild(a);
  }
  return box;
}

function onModeChange(redraw) {
  const observer = new MutationObserver(redraw);
  observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-mode'] });
  return observer;
}

/** A map with the given points (JSON: [{lat, lng, name, sub, links: [{text, href}]}]), fitted to them. */
export async function show(el, json) {
  const L = await load();
  const map = baseMap(L, el, {});
  const layer = L.layerGroup().addTo(map);
  let points = [];

  const draw = fit => {
    layer.clearLayers();
    for (const p of points) dot(L, p.lat, p.lng).bindPopup(popup(p)).addTo(layer);
    if (!fit) return;
    if (points.length === 0) map.setView(netherlands, 7);
    else if (points.length === 1) map.setView([points[0].lat, points[0].lng], 15);
    else map.fitBounds(points.map(p => [p.lat, p.lng]), { padding: [40, 40], maxZoom: 15 });
  };

  points = JSON.parse(json);
  draw(true);
  const observer = onModeChange(() => draw(false));
  return {
    update(next) { points = JSON.parse(next); draw(true); },
    dispose() { observer.disconnect(); map.remove(); },
  };
}

/** A map to put one point on: a click sets it and calls dotnet.Picked(lat, lng). */
export async function pick(el, lat, lng, dotnet) {
  const L = await load();
  const map = baseMap(L, el, {});
  let marker = null;

  const set = (la, ln, zoom) => {
    if (la === null || ln === null) {
      marker?.remove();
      marker = null;
      map.setView(netherlands, 7);
      return;
    }
    marker?.remove();
    marker = dot(L, la, ln).addTo(map);
    map.setView([la, ln], zoom ?? Math.max(map.getZoom(), 15));
  };

  map.on('click', e => {
    set(e.latlng.lat, e.latlng.lng, map.getZoom());
    dotnet.invokeMethodAsync('Picked', e.latlng.lat, e.latlng.lng);
  });
  set(lat, lng, 15);
  const observer = onModeChange(() => { if (marker) { const p = marker.getLatLng(); set(p.lat, p.lng, map.getZoom()); } });
  return {
    set(la, ln) { set(la, ln); },
    dispose() { observer.disconnect(); map.remove(); },
  };
}

/** Looks up an address with OpenStreetMap's Nominatim, from the browser; returns JSON [{name, city, label, lat, lng}]. */
export async function search(query) {
  const url = 'https://nominatim.openstreetmap.org/search?format=jsonv2&addressdetails=1&limit=5&accept-language=nl&q='
    + encodeURIComponent(query);
  const response = await fetch(url, { headers: { Accept: 'application/json' } });
  if (!response.ok) return '[]';
  const results = await response.json();
  // Nominatim's display_name repeats the whole administrative chain; keep the first parts, the
  // street and the town, and drop results that would read the same.
  const seen = new Set();
  const found = [];
  for (const r of results) {
    const a = r.address || {};
    const city = a.city || a.town || a.village || a.municipality || '';
    const street = a.road ? [a.road, a.house_number].filter(Boolean).join(' ') : '';
    const parts = [r.name, street, city].filter((p, i, all) => p && all.indexOf(p) === i);
    const label = parts.length ? parts.join(', ') : r.display_name;
    if (seen.has(label)) continue;
    seen.add(label);
    found.push({ name: r.name || '', city, label, lat: Number(r.lat), lng: Number(r.lon) });
  }
  return JSON.stringify(found);
}
