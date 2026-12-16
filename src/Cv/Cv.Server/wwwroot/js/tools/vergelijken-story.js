// What there is to play with below the tool: find the longest row yourself, and walk the street map of Myers.
import { $, $$, put, randomBelow } from "../tool.js";
import { diff } from "./vergelijken-diff.js";

let [old, fresh] = ["ABCABBA", "CBABAC"].map((row) => [...row]);
/** The places in the old row of a longest row both have. */
const kept = () => diff(old, fresh).removed.flatMap((removed, i) => (removed ? [] : [i]));
const listed = (items) => (items.length > 1 ? `${items.slice(0, -1).join(", ")} en ${items.at(-1)}` : items[0]);

// ---------- The longest row ----------

const isChosen = (button) => button.getAttribute("aria-pressed") === "true";
const choose = (button, on) => button.setAttribute("aria-pressed", String(on));

/** Where the chosen stops are in the new row, each as early as possible, up to the first one that is missing. */
function find(stops) {
  const places = [];
  for (const i of stops) {
    const place = fresh.indexOf(old[i], (places.at(-1) ?? -1) + 1);
    if (place < 0) break;
    places.push(place);
  }
  return places;
}

function judge() {
  const stops = $$("#stops-old button").flatMap((button, i) => (isChosen(button) ? [i] : []));
  const places = find(stops);
  $$("#stops-new span").forEach((stop, i) => stop.classList.toggle("kept", places.includes(i)));
  put("thread-says", verdict(stops, places));
}

function verdict(stops, places) {
  if (stops.length === 0) return "Nog niets gekozen.";
  if (places.length < stops.length) {
    const before = places.length > 0 ? ` na ${listed(stops.slice(0, places.length).map((i) => old[i]))}` : "";
    return `Dat past niet: onderaan komt${before} geen ${old[stops[places.length]]} meer. Laat er een los.`;
  }
  if (stops.length < kept().length) return `${stops.length} op rij, en het past. Er bestaat een langere.`;
  const gone = old.filter((_, i) => !stops.includes(i));
  const extra = fresh.filter((_, i) => !places.includes(i));
  return `${stops.length} op rij, en langer kan niet. Wat overblijft is het verschil: ${listed(gone)} weg, ${listed(extra)} erbij.`;
}

function chooseAll(stops) {
  $$("#stops-old button").forEach((button, i) => choose(button, stops.includes(i)));
  judge();
}

$("#stops-old").addEventListener("click", (event) => {
  const button = event.target.closest("button");
  if (!button) return;
  choose(button, !isChosen(button));
  judge();
});
$("#thread-answer").addEventListener("click", () => chooseAll(kept()));
$("#thread-clear").addEventListener("click", () => chooseAll([]));
$("#thread-other").addEventListener("click", () => {
  // As long as the first two, so the same buttons and the same street map do. Not too easy, and never without an answer.
  const row = (length) => Array.from({ length }, () => "ABCD"[randomBelow(4)]);
  do [old, fresh] = [row(old.length), row(fresh.length)];
  while (kept().length < 3 || kept().length > 4);
  $$("#stops-old button").forEach((button, i) => (button.textContent = old[i]));
  $$("#stops-new span").forEach((stop, i) => (stop.textContent = fresh[i]));
  chooseAll([]);
  drawMap();
  restart();
});

// ---------- The street map ----------

const cell = 40;
let path = [[0, 0]];

function drawMap() {
  $$("#street-map text").forEach((name, i) => (name.textContent = [...old, ...fresh][i]));
  const shortcuts = old.flatMap((stop, x) => fresh.flatMap((other, y) => (stop === other ? [[x + 1, y + 1]] : [])));
  $("#street-map .shortcuts").replaceChildren(
    ...shortcuts.map(([x, y]) => {
      const line = document.createElementNS("http://www.w3.org/2000/svg", "line");
      for (const [key, value] of Object.entries({ x1: x, y1: y, x2: x + 1, y2: y + 1 })) line.setAttribute(key, value * cell);
      return line;
    }),
  );
}

const atEnd = ([x, y]) => x === old.length && y === fresh.length;
const equalHere = ([x, y]) => x < old.length && y < fresh.length && old[x] === fresh[y];
/** Straight steps cost one, shortcuts nothing. */
const costOf = (steps) => steps.slice(1).filter(([x, y], i) => x === steps[i][0] || y === steps[i][1]).length;

function showPath() {
  const [x, y] = path.at(-1);
  $("#street-map .route").setAttribute("points", path.map((corner) => corner.map((n) => cell * (n + 1)).join()).join(" "));
  $("#street-map .here").setAttribute("cx", cell * (x + 1));
  $("#street-map .here").setAttribute("cy", cell * (y + 1));
  const open = { right: x < old.length, down: y < fresh.length, both: equalHere([x, y]) };
  // Not disabled: then the keyboard would lose its place.
  for (const button of $$("[data-walk]")) button.setAttribute("aria-disabled", String(!open[button.dataset.walk]));
  put("walk-says", progress([x, y]));
}

function progress(here) {
  const [x, y] = here;
  const cost = costOf(path);
  const steps = cost === 1 ? "1 stap" : `${cost} stappen`;
  if (atEnd(here)) {
    const best = old.length + fresh.length - 2 * kept().length;
    return cost === best ? `Je bent er met ${steps}. Korter kan niet.` : `Je bent er met ${steps}. Het kan in ${best}.`;
  }
  if (equalHere(here)) return `${steps} betaald. Allebei een ${old[x]}, dus schuin is gratis.`;
  const choices = [x < old.length ? `haal ${old[x]} weg` : "", y < fresh.length ? `zet ${fresh[y]} erbij` : ""].filter(Boolean);
  return `${steps} betaald. Nu: ${choices.join(" of ")}.`;
}

function restart() {
  path = [[0, 0]];
  showPath();
}

for (const button of $$("[data-walk]")) {
  button.addEventListener("click", () => {
    if (button.getAttribute("aria-disabled") === "true") {
      put("walk-says", button.dataset.walk === "both" ? "Schuin kan alleen waar de twee haltes gelijk zijn." : "Hier houdt de stad op.");
      return;
    }
    const [x, y] = path.at(-1);
    path.push({ right: [x + 1, y], down: [x, y + 1], both: [x + 1, y + 1] }[button.dataset.walk]);
    showPath();
  });
}
$("#walk-restart").addEventListener("click", restart);
$("#walk-answer").addEventListener("click", () => {
  const { removed, added } = diff(old, fresh);
  path = [[0, 0]];
  while (!atEnd(path.at(-1))) {
    const [x, y] = path.at(-1);
    path.push(removed[x] ? [x + 1, y] : added[y] ? [x, y + 1] : [x + 1, y + 1]);
  }
  showPath();
});

judge();
restart();
