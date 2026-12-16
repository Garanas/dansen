import { $, checked, download, dutch, put, run } from "../tool.js";
import { textOf } from "../csv.js";
import { linesOf } from "./vergelijken-lines.js";
import "./vergelijken-story.js";

const largest = 2_000_000;
const mostRows = 2000;
const context = 3;

// A textarea turns every line end into \n. So the text of a file is kept here, with its own line ends.
const sides = Object.fromEntries(["before", "after"].map((id) => [id, { text: $(`#${id}`).value, name: "", note: "" }]));

function calculate(event) {
  // Choosing a file counts as input too; `open` follows when the file has been read.
  if (event?.target.type === "file") return;
  const id = event?.target.id;
  if (id === "only-changes") return show();
  if (id in sides) {
    const side = sides[id];
    const typed = event.target.value;
    side.text = usesCrLf(side.text) ? typed.replaceAll("\n", "\r\n") : typed;
  }
  about();
  start();
}

const usesCrLf = (text) => text.includes("\r\n") && !/(^|[^\r])\n/.test(text);

function about() {
  for (const [id, { text, name, note }] of Object.entries(sides)) {
    const ends = usesCrLf(text) ? "regeleinden van Windows (CRLF)" : text.includes("\r\n") ? "twee soorten regeleinden door elkaar" : "";
    put(`${id}-about`, [name, lines(linesOf(text).lines.length), ends, note].filter(Boolean).join(" · "));
  }
}

const lines = (count) => (count === 1 ? "1 regel" : `${dutch(count)} regels`);

// ---------- Comparing, in a worker ----------

let worker;
let busy = false;
let slow;
let result;

/** Compares what is there now. What was still being worked on no longer matters. */
function start() {
  if (busy) {
    worker?.terminate();
    worker = undefined;
    busy = false;
  }
  clearTimeout(slow);
  const [before, after] = [sides.before.text, sides.after.text];
  if (Math.max(before.length, after.length) > largest) return fail(`Een tekst mag hier hoogstens ${dutch(largest / 1e6)} miljoen tekens hebben.`);

  const question = {
    before,
    after,
    options: { ignoreSpace: checked("ignore-space"), ignoreCase: checked("ignore-case") },
    name: sides.before.name || sides.after.name || "tekst.txt",
  };
  busy = true;
  slow = setTimeout(() => put("summary", "Bezig met vergelijken…"), 400);
  worker ??= new Worker(new URL("vergelijken-worker.js", import.meta.url), { type: "module" });
  worker.onmessage = ({ data }) => finish(data);
  // A browser from before 2023 has no modules in a worker. Then the page does it itself.
  worker.onerror = async () => {
    const { compare, patchOf } = await import("./vergelijken-lines.js");
    const compared = compare(question.before, question.after, question.options);
    finish({ ...compared, patch: patchOf(compared, question.name) });
  };
  worker.postMessage(question);
}

function finish(answer) {
  busy = false;
  clearTimeout(slow);
  result = answer;
  show();
}

function fail(message) {
  result = undefined;
  put("compare-error", message);
  $("#compare-error").hidden = false;
  put("summary", "");
  for (const id of ["unseen", "diff", "diff-more", "as-patch"]) $(`#${id}`).hidden = true;
}

// ---------- Showing ----------

function show() {
  if (!result) return;
  const { rows, removed, added, shortest, patch } = result;
  const same = removed + added === 0;
  $("#compare-error").hidden = true;
  put("summary", summary(same));
  say("unseen", unseenHint(rows));

  const shown = same && checked("only-changes") ? [] : folded(rows);
  $("#diff").hidden = shown.length === 0;
  $("#diff-rows").replaceChildren(...shown.slice(0, mostRows).map((row) => (row.fold ? foldRow(row) : diffRow(row))));
  const cut = shown.length > mostRows ? `Dit zijn de eerste ${dutch(mostRows)} rijen. De patch bevat alles.` : "";
  const rough = shortest ? "" : "De teksten verschillen zo veel dat er misschien een korter verschil bestaat. Wat hier staat klopt wel.";
  say("diff-more", [cut, rough].filter(Boolean).join(" "));

  $("#as-patch").hidden = same;
  put("patch", patch);
  put("patch-note", checked("ignore-space") || checked("ignore-case") ? "Wat je nu negeert, staat er niet in." : "");
}

/** A line of text that is only there when it has something to say. */
function say(id, text) {
  put(id, text);
  $(`#${id}`).hidden = !text;
}

function summary(same) {
  const { before, after, rows, removed, added } = result;
  if (before.lines.length + after.lines.length === 0) return "Vul twee teksten in, of open twee bestanden.";
  if (same) return sides.before.text === sides.after.text ? "De teksten zijn precies gelijk." : "De teksten zijn gelijk, op wat je negeert na.";
  return `${lines(added)} erbij, ${dutch(removed)} weg, ${dutch(rows.filter(({ equal }) => equal).length)} gelijk.`;
}

/** "These look equal, but…" */
function unseenHint(rows) {
  const hints = [];
  const strange = rows.filter((row) => row.unseen?.length > 0);
  if (strange.length > 0) {
    const reasons = [...new Set(strange.flatMap((row) => row.unseen))];
    const what = reasons.length > 1 ? `${reasons.slice(0, -1).join(", ")} en ${reasons.at(-1)}` : reasons[0];
    hints.push(`${lines(strange.length)} ${strange.length === 1 ? "ziet er hetzelfde uit, maar is" : "zien er hetzelfde uit, maar zijn"} het niet. Het verschil zit in: ${what}.`);
    if (reasons.some((reason) => /spaties|regeleinden/.test(reason))) hints.push("Met ‘Witruimte negeren’ sla je spaties, tabs en regeleinden over.");
  }
  if (rows.some((row) => row.lineEnd)) {
    hints.push(`Alleen de ${result.before.ended ? "eerste" : "tweede"} tekst eindigt met een nieuwe regel. Ook dat telt als een verschil, al zie je het niet.`);
  }
  return hints.join(" ");
}

/** The rows with long equal stretches put together as { fold: rows }. */
function folded(rows) {
  if (!checked("only-changes")) return rows;
  const near = new Uint8Array(rows.length);
  rows.forEach(({ equal }, i) => {
    if (!equal) near.fill(1, Math.max(0, i - context), i + context + 1);
  });
  const shown = [];
  rows.forEach((row, i) => {
    if (near[i]) shown.push(row);
    else if (shown.at(-1)?.fold) shown.at(-1).fold.push(row);
    else shown.push({ fold: [row] });
  });
  return shown.flatMap((row) => (row.fold?.length === 1 ? row.fold : [row]));
}

function foldRow({ fold }) {
  const part = fold.length > mostRows ? `De eerste ${dutch(mostRows)} van ${dutch(fold.length)} gelijke regels tonen` : `${dutch(fold.length)} gelijke regels tonen`;
  const button = make("button", "", part);
  button.type = "button";
  const cell = make("td");
  cell.colSpan = 2;
  cell.append(button);
  const row = make("tr", "fold");
  row.append(cell);
  button.addEventListener("click", () => {
    const opened = fold.slice(0, mostRows).map(diffRow);
    row.replaceWith(...opened);
    // The button is gone; the keyboard goes on from here.
    opened[0].tabIndex = -1;
    opened[0].focus();
  });
  return row;
}

function diffRow(entry) {
  const row = make("tr", entry.equal ? "same" : "");
  row.append(side(entry, "a"), side(entry, "b"));
  return row;
}

const unseenSigns = { "\t": "→\t", "\u00a0": "°", "\r": "\\r", " ": "·" };
/** White space with a sign for it: without one there is nothing to see in a mark. */
const visible = (text) =>
  text
    .replace(/[\t\u00a0\r ]/g, (c) => unseenSigns[c])
    .replace(/[\u00ad\u2000-\u200f\u202f\u2060\u3000\ufeff]/g, (c) => `\\u${c.charCodeAt(0).toString(16).padStart(4, "0")}`);

function side({ a, b, equal, marks, unseen, lineEnd }, which) {
  const old = which === "a";
  const line = old ? a : b;
  if (line === undefined) return make("td", "nothing");
  const text = old ? result.before : result.after;
  const cell = make("td", equal ? "" : old ? "removed" : "added");
  const sign = make("span", "sign", equal ? "" : old ? "−" : "+");
  sign.setAttribute("aria-hidden", "true");
  const words = make("span", "line-text");
  if (!equal) words.append(make("span", "aloud", old ? "Weg: " : "Erbij: "));
  for (const [piece, changed] of marks?.[old ? 0 : 1] ?? [[text.lines[line], false]]) {
    if (!changed) words.append(piece);
    else words.append(make(old ? "del" : "ins", "", unseen.length > 0 || !piece.trim() ? visible(piece) : piece));
  }
  if (lineEnd && !text.ended) words.append(make("span", "no-line-end", " geen nieuwe regel aan het eind"));
  cell.append(make("span", "line-number", line + 1), sign, words);
  return cell;
}

function make(name, className = "", text = "") {
  const element = document.createElement(name);
  if (className) element.className = className;
  element.textContent = text;
  return element;
}

// ---------- Files, swapping, saving ----------

async function open(id, file) {
  if (file.size > largest) {
    return fail(`${file.name} is groter dan ${dutch(largest / 1e6)} MB. Zo’n groot bestand vergelijk je beter met git of diff op je eigen computer.`);
  }
  const read = await readFile(file);
  if (read.text.includes("\0")) {
    return fail(`${file.name} is geen tekstbestand. Van een Word-bestand of pdf kun je de tekst kopiëren en hier plakken.`);
  }
  sides[id] = { ...read, name: file.name };
  $(`#${id}`).value = read.text;
  about();
  start();
}

/** The text as it is in the file, with a byte order mark if it has one: a patch has to fit exactly. */
async function readFile(file) {
  try {
    return { text: new TextDecoder("utf-8", { fatal: true, ignoreBOM: true }).decode(await file.arrayBuffer()), note: "" };
  } catch {
    return { text: await textOf(file), note: "geen UTF-8, dus een patch past misschien niet" };
  }
}

for (const id of Object.keys(sides)) {
  const input = $(`#${id}-file`);
  input.addEventListener("change", async () => {
    const [file] = input.files;
    if (file) await open(id, file);
    // So that the same file can be chosen again after it has changed.
    input.value = "";
  });

  const area = $(`[data-side="${id}"]`);
  const hasFile = (event) => event.dataTransfer?.types.includes("Files");
  area.addEventListener("dragover", (event) => {
    if (!hasFile(event)) return;
    event.preventDefault();
    area.classList.add("dropping");
  });
  area.addEventListener("dragleave", () => area.classList.remove("dropping"));
  area.addEventListener("drop", (event) => {
    area.classList.remove("dropping");
    if (!hasFile(event)) return;
    event.preventDefault();
    open(id, event.dataTransfer.files[0]);
  });
}

$("#swap").addEventListener("click", () => {
  [sides.before, sides.after] = [sides.after, sides.before];
  for (const [id, { text }] of Object.entries(sides)) $(`#${id}`).value = text;
  about();
  start();
});

$("#save-patch").addEventListener("click", () => {
  const name = (sides.before.name || sides.after.name || "tekst").replace(/\.[^.]+$/, "");
  download(`${name}.patch`, new Blob([result.patch], { type: "text/x-diff" }));
});

run(calculate);
