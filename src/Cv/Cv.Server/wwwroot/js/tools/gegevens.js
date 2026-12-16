import { $, $$, checked, download, dutch, put, run, value } from "../tool.js";
import { textOf } from "../csv.js";
import { CORE_SCHEMA, YAML11_SCHEMA, load } from "../js-yaml.js";
import { convert, detect, formats } from "./gegevens-convert.js";

// ---------- The tool ----------

const mostBytes = 5_000_000;
const mostShown = 60_000; // characters; the rest is only copied and saved
const types = { csv: "text/csv", json: "application/json", yaml: "application/yaml" };
// What a file's name says about what is in it, as long as nobody types over it.
const endings = { csv: "csv", tsv: "csv", json: "json", yaml: "yaml", yml: "yaml" };
let picked = {};
let current = null;

// All that Output shows may be cut short; copying takes everything.
const all = document.createElement("div");
all.id = "whole-result";
all.hidden = true;
$("#made").append(all);
$('[data-copy="result"]').dataset.copy = all.id;

let worker = null;
let waiting = null;
let busy = false;

/** One conversion at a time; a newer question stops a slow older one. */
function ask(question) {
  if (busy) {
    worker.terminate();
    worker = null;
  }
  if (!worker) {
    worker = new Worker(new URL("gegevens-worker.js", import.meta.url), { type: "module" });
    worker.onmessage = ({ data }) => {
      busy = false;
      show(data);
    };
    worker.onerror = (event) => {
      event.preventDefault();
      worker.terminate();
      worker = null;
      busy = false;
      show({ mistake: "Dit lukt je browser niet. Misschien is het te groot of te diep, of is je browser wat ouder." });
    };
  }
  busy = true;
  worker.postMessage(question);
}

run((event) => {
  if (event?.target.id === "file") return;
  if (event?.target.id === "source") picked = {};
  const source = value("source");
  const from = value("from") === "auto" ? (picked.format ?? detect(source)) : value("from");
  put("detected", source.trim() ? `Herken het zelf (${formats[from]})` : "Herken het zelf");
  $("#from-csv").hidden = from !== "csv";
  $("#to-csv").hidden = value("to") !== "csv";
  put(
    "separator-help",
    value("separator") === ";"
      ? "Met een komma in decimale getallen, en met een onzichtbaar teken (BOM) vooraan in het bestand. Zo leest Excel ook de é en ë goed."
      : "Met een punt in decimale getallen. Het bestand is gewone UTF-8, zonder BOM.",
  );
  clearTimeout(waiting);
  if (source.length > mostBytes) return show({ mistake: tooLarge });
  if (!source.trim()) {
    worker?.terminate();
    worker = null;
    busy = false;
    return show({ text: "", file: "", notes: [] });
  }
  const options = {
    from: value("from") === "auto" ? (picked.format ?? "auto") : value("from"),
    to: value("to"),
    header: checked("header"),
    types: checked("types"),
    separator: value("separator"),
    harmless: checked("harmless"),
  };
  // Small things at once, large ones when the typing stops.
  waiting = setTimeout(() => ask({ source, options }), source.length > 50_000 ? 400 : 0);
});

const tooLarge = `Dit is te groot. Dit gereedschap kan tot ${dutch(mostBytes / 1e6)} MB aan.`;

function show(answer) {
  current = answer;
  $("#problem").hidden = !answer.mistake;
  $("#made").hidden = Boolean(answer.mistake);
  if (answer.mistake) {
    const { at, mistake } = answer;
    const place = at === undefined ? "" : `Fout op regel ${value("source").slice(0, at).split("\n").length}. `;
    put("error", place + mistake);
    $("#go-to-mistake").hidden = at === undefined;
    $("#notes").replaceChildren();
    all.textContent = "";
    return;
  }
  const { text, size, notes } = answer;
  all.textContent = text;
  put("result", text.slice(0, mostShown));
  $("#cut").hidden = text.length <= mostShown;
  put("cut", `Je ziet hier het begin: ${dutch(mostShown)} van de ${dutch(text.length)} tekens. Kopiëren en bewaren doe je met alles.`);
  $("#save").disabled = !answer.file;
  const some = (number, one, many) => `${dutch(number)} ${number === 1 ? one : many}`;
  put("summary", size ? `${some(size.rows, "rij", "rijen")}, ${some(size.columns, "kolom", "kolommen")}` : "");
  $("#notes").replaceChildren(
    ...notes.map((note) => {
      const item = document.createElement("li");
      item.textContent = note;
      return item;
    }),
  );
}

$("#save").addEventListener("click", () => {
  const to = value("to");
  download(`${picked.name ?? "gegevens"}.${to}`, new Blob([current.file], { type: types[to] }));
});

$("#go-to-mistake").addEventListener("click", () => {
  const source = $("#source");
  source.focus();
  source.setSelectionRange(current.at, current.at + 1);
  // A browser does not always scroll to a selection that a script made.
  const line = source.value.slice(0, current.at).split("\n").length;
  source.scrollTop = (line - 3) * parseFloat(getComputedStyle(source).lineHeight);
});

async function take(file) {
  if (!file) return;
  if (file.size > mostBytes) return show({ mistake: tooLarge });
  let text;
  try {
    text = await textOf(file);
  } catch {
    return show({ mistake: "Je browser kan dit bestand niet lezen." });
  }
  if (text.slice(0, 2000).includes("\0")) {
    return show({ mistake: "Dit is geen tekstbestand. Heb je een Excel-bestand, kies daar dan ‘Opslaan als’ en CSV." });
  }
  $("#source").value = text;
  $("#source").dispatchEvent(new Event("input", { bubbles: true }));
  const [, name, ending] = /^(.*?)(?:\.([^.]*))?$/.exec(file.name);
  picked = { name, format: endings[ending?.toLowerCase()] };
  if (picked.format) $("#from").value = "auto";
  $("#from").dispatchEvent(new Event("input", { bubbles: true }));
}
$("#file").addEventListener("change", () => take($("#file").files[0]));
$("#tool").addEventListener("dragover", (event) => event.preventDefault());
$("#tool").addEventListener("drop", (event) => {
  if (!event.dataTransfer.files.length) return; // text that is dragged goes where it is dropped
  event.preventDefault();
  take(event.dataTransfer.files[0]);
});

// ---------- The story: one shopping list, written three ways ----------

// Which lines of each are about the second thing on the list.
const second = { csv: [2, 3], json: [5, 9], yaml: [2, 4] };
function writeThree() {
  const list = [
    { product: "appels", aantal: 6 },
    { product: value("story-product"), aantal: Math.min(999, Math.max(0, Math.floor(Number(value("story-amount"))) || 0)) },
    { product: "brood", aantal: 1 },
  ];
  for (const [to, [from, until]] of Object.entries(second)) {
    const { text } = convert(JSON.stringify(list), { from: "json", to });
    const lines = text.split("\n");
    const mark = document.createElement("mark");
    mark.textContent = lines.slice(from, until).join("\n");
    $(`#paper-${to}`).replaceChildren(
      `${lines.slice(0, from).join("\n")}\n`,
      mark,
      `\n${lines.slice(until).join("\n")}`,
    );
    put(`length-${to}`, `${text.length} tekens`);
  }
}
$("#story-product").addEventListener("input", writeThree);
$("#story-amount").addEventListener("input", writeThree);
writeThree();

// ---------- The story: what YAML makes of it ----------

const reasons = {
  NO: "In YAML 1.1 betekenen no, off en false allemaal ‘nee’. In 1.2 doet alleen false dat nog.",
  "22:30": "YAML 1.1 rekent ook in zestigtallen, zoals een klok: 22 × 60 + 30 = 1350. In 1.2 is dat eruit.",
  "1.10": "In beide versies een getal, en dan is 1,10 hetzelfde als 1,1. Voor een prijs maakt dat niet uit, maar versie 1.10 komt na 1.9.",
  "0201234567":
    "Een nul vooraan betekent in YAML 1.1: tel met acht cijfers in plaats van tien. YAML 1.2 doet dat niet meer, maar gooit de nul wel weg.",
};
let surprise = "NO";
function showSurprise() {
  const quoted = checked("surprise-quotes");
  const button = $(`[data-surprise="${surprise}"]`);
  const written = button.textContent.replace(surprise, quoted ? `"${surprise}"` : surprise);
  $$("[data-surprise]").forEach((other) => other.setAttribute("aria-pressed", other === button));
  put("surprise-written", written);
  for (const [id, schema] of [["reading-old", YAML11_SCHEMA], ["reading-new", CORE_SCHEMA]]) {
    const read = Object.values(load(written, { schema }))[0];
    put(id, JSON.stringify(read));
    put(`${id}-kind`, { boolean: "ja of nee", number: "getal", string: "tekst" }[typeof read]);
  }
  put("surprise-why", quoted ? "Tussen aanhalingstekens valt er niets te raden. Het blijft in beide versies precies wat je schreef." : reasons[surprise]);
}
$("#surprises").addEventListener("click", (event) => {
  const button = event.target.closest("[data-surprise]");
  if (!button) return;
  surprise = button.dataset.surprise;
  showSurprise();
});
$("#surprise-quotes").addEventListener("change", showSurprise);
showSurprise();

// ---------- The story: a box does not fit in a table ----------

function showWay(way) {
  $$("[data-way]").forEach((button) => button.setAttribute("aria-pressed", button.dataset.way === way));
  $$("[data-way-shown]").forEach((section) => (section.hidden = section.dataset.wayShown !== way));
}
$("#ways").hidden = false;
$("#ways").addEventListener("click", (event) => {
  const button = event.target.closest("[data-way]");
  if (button) showWay(button.dataset.way);
});
showWay("columns");
