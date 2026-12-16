import { $, $$, checked, dutch, put, run, value } from "../tool.js";
import { parse, place, print, sorted, warnings } from "./json-parser.js";

const indents = { 2: "  ", 4: "    ", tab: "\t", compact: "" };
// The boxes in the story show this many things, and boxes in boxes this deep.
const mostThings = 60;
const deepestBox = 5;
let mistakeAt = 0;

run(() => {
  const source = value("source");
  let tree = null;
  let mistake = null;
  if (source.trim()) {
    try {
      tree = parse(source);
    } catch (error) {
      if (error.at === undefined) throw error;
      mistake = error;
    }
  }
  $("#valid").hidden = !tree;
  $("#error").hidden = !mistake;
  $("#mistake").hidden = !mistake;
  $("#formatted").hidden = Boolean(mistake);
  put("result", tree ? print(checked("sort") ? sorted(tree) : tree, indents[value("indent")]) : "");
  $("#warnings").replaceChildren(...(tree ? advice(tree) : []).map((text) => element("li", "", text)));
  if (mistake) showMistake(source, mistake);
  if (tree) showBoxes(tree);
});

function element(tag, className = "", text = "") {
  const made = document.createElement(tag);
  made.className = className;
  made.textContent = text;
  return made;
}

/** The sentence, and the part of the line around the mistake with the mistake marked. */
function showMistake(source, mistake) {
  mistakeAt = mistake.at;
  const { line, column } = place(source, mistakeAt);
  put("error", `Fout op regel ${line}, teken ${column}. ${mistake.message}`);

  const start = source.lastIndexOf("\n", mistakeAt - 1) + 1;
  const end = source.indexOf("\n", mistakeAt) < 0 ? source.length : source.indexOf("\n", mistakeAt);
  const from = Math.max(start, mistakeAt - 30);
  const [wrong = ""] = source.slice(mistakeAt, end);
  const after = mistakeAt + wrong.length;
  $("#mistake-line").replaceChildren(
    (from > start ? "…" : "") + source.slice(from, mistakeAt),
    // Nothing there, or something invisible: then the mark itself shows the place.
    element("mark", "", wrong.trim() || " "),
    source.slice(after, Math.min(end, after + 30)) + (end > after + 30 ? "…" : ""),
  );
}

$("#go-to-mistake").addEventListener("click", () => {
  const source = $("#source");
  source.focus();
  source.setSelectionRange(mistakeAt, mistakeAt + 1);
});

function advice(tree) {
  const { rounded, doubles } = warnings(tree);
  const some = (list) => [...new Set(list)].slice(0, 3);
  return [
    ...some(rounded).map((raw) =>
      Number.isFinite(Number(raw))
        ? `JavaScript maakt van ${shorten(raw)} het getal ${Number(raw)}. Hier blijft het staan zoals je het schreef. Verstuur het liever als tekst.`
        : `Het getal ${shorten(raw)} is te groot voor JavaScript. Hier blijft het staan zoals je het schreef.`,
    ),
    ...some(doubles).map(
      (name) => `De naam “${shorten(name)}” staat er twee keer in dezelfde { }. De meeste programma’s houden alleen de laatste.`,
    ),
  ];
}

function shorten(text, length = 40) {
  return text.length > length ? `${text.slice(0, length)}…` : text;
}

// ---------- Boxes in boxes: the JSON from the tool ----------
function showBoxes(tree) {
  let left = mostThings;
  let first = null;

  function draw(value, steps) {
    left--;
    const step = steps.at(-1);
    const name = step === undefined ? "" : typeof step === "number" ? String(step) : JSON.parse(step);
    const thing = element("button", "thing");
    thing.type = "button";
    thing.setAttribute("aria-pressed", "false");
    if (name) thing.append(element("b", "", shorten(name)), " ");
    thing.append(contents(value, steps.length === 0));
    thing.addEventListener("click", () => choose(thing, value, steps));
    if (!first || (!value.items && steps.length > first.steps.length)) first = { thing, value, steps };
    if (!value.items?.length || steps.length >= deepestBox) return thing;

    const box = element("div", `json-box ${value.type}`);
    const inside = element("div");
    box.append(thing, inside);
    value.items.forEach((item, i) => {
      if (left > 0) inside.append(draw(item.value, [...steps, item.name ?? i]));
      else if (!inside.querySelector(":scope > .more"))
        inside.append(element("p", "more small faint", `en nog ${value.items.length - i}`));
    });
    return box;
  }

  $("#boxes").replaceChildren(draw(tree, []));
  choose(first.thing, first.value, first.steps);
}

function contents(value, whole) {
  if (!value.items) return shorten(value.raw);
  if (whole) return value.type === "object" ? "de hele doos" : "de hele lijst";
  if (value.items.length === 0) return value.type === "object" ? "lege doos" : "lege lijst";
  return value.type === "object" ? "doos" : `lijst van ${value.items.length}`;
}

/** Shows the way to a value: as a program writes it and as you would say it. */
function choose(thing, value, steps) {
  $$("#boxes [aria-pressed=true]").forEach((other) => other.setAttribute("aria-pressed", "false"));
  thing.setAttribute("aria-pressed", "true");
  put("path", `data${steps.map(accessor).join("")}`);

  const way = steps.map((step, i) => {
    const last = i === steps.length - 1;
    if (typeof step === "number") return `pak nummer ${step}`;
    return `${last && i > 0 ? "kijk bij" : "open"} “${shorten(JSON.parse(step))}”`;
  });
  const found = value.items
    ? `een ${value.type === "object" ? "doos" : "lijst"} met ${value.items.length} ${value.items.length === 1 ? "ding" : "dingen"}`
    : shorten(value.raw);
  const sentence = way.length > 1 ? `${way.slice(0, -1).join(", ")} en ${way.at(-1)}` : way[0];
  put(
    "path-words",
    sentence ? `${sentence[0].toUpperCase()}${sentence.slice(1)}. Daar ligt ${found}.` : `Dit is alles bij elkaar: ${found}.`,
  );
}

function accessor(step) {
  if (typeof step === "number") return `[${step}]`;
  const name = JSON.parse(step);
  return /^[\p{L}_$][\p{L}\d_$]*$/u.test(name) ? `.${name}` : `[${step}]`;
}

// ---------- Spot the mistake ----------
const mistakes = $$(".mistake");
const next = $("#next-mistake");
let current = 0;

function showRound(round) {
  current = round;
  mistakes.forEach((mistake, i) => (mistake.hidden = i !== round));
  const mistake = mistakes[round];
  $$("button", mistake).forEach((line) => (line.disabled = false));
  $$(".found, .checked", mistake).forEach((line) => line.classList.remove("found", "checked"));
  $(".mistake-hint", mistake).hidden = true;
  $(".mistake-answer", mistake).hidden = true;
  next.hidden = true;
}

function pickLine(mistake, line) {
  const hint = $(".mistake-hint", mistake);
  hint.hidden = false;
  if (line.dataset.wrong === undefined) {
    line.classList.add("checked");
    hint.textContent =
      line.dataset.stuck === undefined
        ? "Deze regel klopt. Kijk nog eens naar de andere."
        : "Bijna. Hier loopt de computer vast, maar de fout staat een regel hoger.";
    return;
  }
  line.classList.add("found");
  $$("button", mistake).forEach((other) => (other.disabled = true));
  hint.textContent = `Gevonden. ${whatTheToolSays($$("button", mistake))}`;
  $(".mistake-answer", mistake).hidden = false;
  next.textContent = current < mistakes.length - 1 ? "Volgende doos" : "Nog een keer";
  next.hidden = false;
}

function whatTheToolSays(lines) {
  const source = lines.map((line) => line.textContent).join("\n");
  try {
    parse(source);
    return "";
  } catch (mistake) {
    const { line, column } = place(source, mistake.at);
    return `Het gereedschap hierboven zou zeggen: regel ${line}, teken ${column}.`;
  }
}

for (const mistake of mistakes) {
  for (const line of $$(".mistake-lines code", mistake)) {
    const button = element("button", "", line.textContent);
    button.type = "button";
    Object.assign(button.dataset, line.dataset);
    button.addEventListener("click", () => pickLine(mistake, button));
    line.replaceWith(button);
  }
}
next.addEventListener("click", () => showRound((current + 1) % mistakes.length));
showRound(0);

// ---------- With air or vacuum packed ----------
const rooms = ["keuken", "zolder", "woonkamer", "badkamer", "gang"];
const size = (text) => new TextEncoder().encode(text).length;

async function zippedSize(text) {
  const zipped = new Blob([text]).stream().pipeThrough(new CompressionStream("gzip"));
  return (await new Response(zipped).arrayBuffer()).byteLength;
}

async function weigh() {
  const count = Number(value("load"));
  put("load-count", String(count));
  const list = Array.from({ length: count }, (_, i) => ({ doos: i + 1, kamer: rooms[i % rooms.length], breekbaar: i % 3 === 0 }));
  const pretty = JSON.stringify(list, null, 2);
  const compact = JSON.stringify(list);
  const weights = { pretty: size(pretty), compact: size(compact) };
  if ("CompressionStream" in window) {
    [weights["pretty-zip"], weights["compact-zip"]] = await Promise.all([zippedSize(pretty), zippedSize(compact)]);
  }
  // The slider may have moved on while this was being zipped.
  if (count !== Number(value("load"))) return;
  const largest = Math.max(...Object.values(weights));
  for (const [name, bytes] of Object.entries(weights)) {
    $(`#bar-${name}`).style.width = `${(bytes / largest) * 100}%`;
    put(`size-${name}`, `${dutch(bytes)} bytes`);
  }
}
$("#load").addEventListener("input", weigh);
weigh();
