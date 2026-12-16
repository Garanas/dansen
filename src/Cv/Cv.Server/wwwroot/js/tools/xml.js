import { $, $$, download, dutch, put, run, value } from "../tool.js";
import { Desk } from "./xml-desk.js";

// ---------- The tool ----------

const mostBytes = 5_000_000;
const mostShown = 60_000; // characters; the rest is only copied and saved
const indents = { 2: "  ", 4: "    ", tab: "\t", compact: "" };
const tooLarge = `Dit is te groot. Dit gereedschap kan tot ${dutch(mostBytes / 1e6)} MB aan.`;
const desk = new Desk();
let current = "";
let fileName = "document";
let waiting = null;
let turn = 0;

// A mistake in the example, to see what happens.
const example = $("#source").defaultValue;
const versions = [
  { xml: example, next: "Zet er een fout in" },
  { xml: example.replace('klasse="2"', 'klasse="3"'), next: "Zet er een andere fout in" },
  { xml: example.replace("</van>", ""), next: "Nog een andere fout" },
  { xml: example.replace("2026-12-21", "21-12-2026"), next: "Herstel het voorbeeld" },
];
const versionNow = () => versions.findIndex(({ xml }) => xml === value("source"));

/** Only while the example is there: nobody wants a mistake in their own XML. */
function offerMistake() {
  const now = versionNow();
  $("#break-it").hidden = now < 0;
  if (now >= 0) put("break-it", versions[now].next);
}

/** Puts a text in a field as if somebody typed it. */
function fill(field, text) {
  $(field).value = text;
  $(field).dispatchEvent(new Event("input", { bubbles: true }));
}
$("#break-it").addEventListener("click", () => fill("#source", versions[(versionNow() + 1) % versions.length].xml));

// What Output shows may be cut short; copying takes everything.
const all = document.createElement("div");
all.id = "whole-result";
all.hidden = true;
$("#made").append(all);
$('[data-copy="result"]').dataset.copy = all.id;

function element(tag, text = "", className = "") {
  const made = document.createElement(tag);
  made.textContent = text;
  made.className = className;
  return made;
}

run((event) => {
  if (event?.target.type === "file") return;
  // Whoever works on with the draft no longer needs the way back.
  if (event?.target.id === "schema") $("#undo-draft").hidden = true;
  offerMistake();
  const [xml, xsd] = [value("source"), value("schema")];
  const mine = ++turn;
  clearTimeout(waiting);
  if (xml.length > mostBytes || xsd.length > mostBytes) return show({ refused: tooLarge });
  if (!xml.trim()) return show({ refused: "Plak je XML of kies een bestand." });
  waiting = setTimeout(
    async () => {
      const answer = await desk.ask({ xml, xsd, indent: indents[value("indent")] });
      if (answer && mine === turn) show(answer, xml, xsd);
    },
    xml.length > 50_000 ? 400 : 60,
  );
});

function state(id, state, text) {
  $(`#${id}`).dataset.state = state;
  put(`${id}-text`, text);
}

function refusalIn({ refused, timedOut, crashed, failed }) {
  if (timedOut) return "Dit duurt te lang, dus ik ben gestopt. Probeer een kleiner stuk. Of kijk of er een patroon in de XSD zit dat blijft zoeken.";
  if (crashed) return "Hier loopt de controle op vast. Meestal is dan een patroon in de XSD te ingewikkeld, of de XML te groot.";
  if (failed) return "De controle kon niet starten. Misschien is je browser te oud, of viel de verbinding weg. Laad de pagina opnieuw.";
  return refused;
}

function show(answer, xml, xsd) {
  const refused = refusalIn(answer);
  $("#errors").replaceChildren();
  $("#notes").replaceChildren();
  $("#made").hidden = Boolean(refused || answer.mistakes);
  if (refused) {
    state("check-form", "none", refused);
    state("check-rules", "none", "Komt na de eerste controle.");
    return;
  }
  if (answer.mistakes) {
    state("check-form", "bad", "Nee. Zolang dit niet klopt, hoort een programma de XML te weigeren.");
    state("check-rules", "none", xsd.trim() ? "Hier kijk ik pas naar als de eerste controle goed is." : "Geen XSD ingevuld.");
    list(answer.mistakes, "#source", "XML");
    return;
  }
  state("check-form", "ok", "Ja, de XML is heel.");
  showRules(answer.schema);
  current = answer.text;
  all.textContent = current;
  put("result", current.slice(0, mostShown));
  $("#cut").hidden = current.length <= mostShown;
  put("cut", `Je ziet hier het begin: ${dutch(mostShown)} van de ${dutch(current.length)} tekens. Kopiëren en bewaren doe je met alles.`);
  $("#notes").replaceChildren(...notesOn(answer, xml, xsd).map((note) => element("li", note)));
}

function showRules(schema) {
  if (!schema) return state("check-rules", "none", "Geen XSD ingevuld, dus dit is niet gecontroleerd.");
  if (schema.mistakes) {
    state("check-rules", "bad", "Dat is niet te zeggen: de XSD zelf klopt niet.");
    return list(schema.mistakes, "#schema", "XSD");
  }
  const { errors, count } = schema;
  if (!count) return state("check-rules", "ok", "Ja, de XML volgt alle regels van de XSD.");
  const most = count > errors.length ? ` Je ziet de eerste ${errors.length}.` : "";
  state("check-rules", "bad", `Nee, er ${count === 1 ? "is 1 fout" : `zijn ${dutch(count)} fouten`}.${most}`);
  list(errors, "#source", "XML");
}

function list(mistakes, field, name) {
  $("#errors").replaceChildren(
    ...mistakes.map(({ line, column, text, original }) => {
      const item = element("li");
      if (line > 0) {
        const button = element("button", `${name}, regel ${line}`, "btn compact");
        button.type = "button";
        button.addEventListener("click", () => goTo($(field), line, column));
        item.append(button);
      }
      const english = element("span", original, "small faint");
      english.lang = "en";
      item.append(element("p", text), english);
      return item;
    }),
  );
}

/** Selects the line in the field, or the character where the parser stopped. */
function goTo(field, line, column) {
  const lines = field.value.split("\n");
  const start = lines.slice(0, line - 1).join("\n").length + (line > 1 ? 1 : 0);
  const length = lines[line - 1]?.length ?? 0;
  field.focus();
  if (column) field.setSelectionRange(start + Math.min(column - 1, length), start + Math.min(column, length));
  else field.setSelectionRange(start, start + length);
  // A browser does not always scroll to a selection that a script made.
  field.scrollTop = (line - 3) * parseFloat(getComputedStyle(field).lineHeight);
}

const encodingIn = (xml) => /^<\?xml[^>]*?\sencoding\s*=\s*["']([^"']+)["']/.exec(xml)?.[1];
const isUtf8 = (encoding) => !encoding || /^(utf-?8|us-ascii)$/i.test(encoding);

function notesOn({ mixed, kept, schema }, xml, xsd) {
  const notes = [];
  const where = ({ count, first }) =>
    count === 1
      ? `één element: “${first.name}” op regel ${first.line}`
      : `${dutch(count)} elementen, het eerste is “${first.name}” op regel ${first.line}`;
  if (mixed.count) notes.push(`Tekst en tags staan door elkaar in ${where(mixed)}. Daar telt elke spatie, dus dat stuk staat er precies zoals het was.`);
  if (kept.count) notes.push(`xml:space="preserve" staat bij ${where(kept)}. Ook daar is niets veranderd.`);
  if (schema?.errors?.some(({ original }) => original.includes("This element is not expected")))
    notes.push("Na een element dat er niet hoort, slaat de controle de rest van dat vak over. Los dat eerst op: er kunnen nog fouten achter zitten.");
  if (schema?.skipped?.length)
    notes.push(`De XSD verwijst naar een ander bestand: ${schema.skipped.join(", ")}. Dat haal ik niet op. Wat daarin staat, is dus niet gecontroleerd.`);
  if (schema?.newer) notes.push("Dit lijkt XSD 1.1. Deze controle kent alleen 1.0 en begrijpt onderdelen als xs:assert niet.");
  if (!xsd.trim() && /\sxsi:(noNamespaceS|s)chemaLocation\s*=/.test(xml))
    notes.push("De XML noemt zelf een schema. Dat haal ik niet op. Plak het in het vak voor de XSD.");
  if (/<!DOCTYPE[^[>]*\s(SYSTEM|PUBLIC)\s/.test(xml)) notes.push("De XML verwijst naar een DTD. Die haal ik niet op en controleer ik niet.");
  if (!isUtf8(encodingIn(xml)))
    notes.push(`Bovenaan staat encoding="${encodingIn(xml)}". Een bestand dat je hier bewaart, is UTF-8, en dat komt er dan ook te staan.`);
  return notes;
}

$("#save").addEventListener("click", () => {
  const encoding = encodingIn(current);
  const text = isUtf8(encoding) ? current : current.replace(encoding, "UTF-8");
  download(`${fileName}.xml`, new Blob([text, "\n"], { type: "application/xml" }));
});

// ---------- Files ----------

/** The text of an XML file, in the encoding that it starts with or names in its first line. */
async function textOf(file) {
  const bytes = new Uint8Array(await file.arrayBuffer());
  const [a, b] = bytes;
  let encoding = null;
  if ((a === 0xfe && b === 0xff) || (a === 0 && b === 0x3c)) encoding = "utf-16be";
  else if ((a === 0xff && b === 0xfe) || (a === 0x3c && b === 0)) encoding = "utf-16le";
  else if (a !== 0xef) encoding = encodingIn(new TextDecoder("latin1").decode(bytes.subarray(0, 200)));
  return new TextDecoder(encoding ?? "utf-8", { fatal: true }).decode(bytes);
}

async function take(file, field) {
  if (!file) return;
  let problem = file.size > mostBytes ? tooLarge : "";
  let text = "";
  if (!problem) {
    try {
      text = await textOf(file);
    } catch {
      problem = `${file.name} is niet als tekst te lezen. Is het wel XML, kijk dan of de encoding in de eerste regel klopt.`;
    }
  }
  if (problem) {
    clearTimeout(waiting);
    turn++; // whatever is still being checked is about something else
    return show({ refused: problem });
  }
  if (field === "#source") fileName = file.name.replace(/\.[^.]*$/, "");
  fill(field, text);
}
$("#file").addEventListener("change", () => take($("#file").files[0], "#source"));
$("#schema-file").addEventListener("change", () => take($("#schema-file").files[0], "#schema"));
$("#tool").addEventListener("dragover", (event) => event.preventDefault());
$("#tool").addEventListener("drop", (event) => {
  const files = [...event.dataTransfer.files];
  if (!files.length) return; // text that is dragged goes where it is dropped
  event.preventDefault();
  const isSchema = ({ name }) => /\.xsd$/i.test(name);
  take(files.find((file) => !isSchema(file)), "#source");
  take(files.find(isSchema), "#schema");
});

// ---------- A draft of an XSD ----------

let before = "";
function tell(text) {
  $("#draft-text").hidden = !text;
  put("draft-text", text);
}
$("#make-draft").addEventListener("click", async () => {
  const xml = value("source");
  if (!xml.trim()) return tell("Er is nog geen XML om naar te kijken.");
  if (xml.length > mostBytes) return tell(tooLarge);
  clearTimeout(waiting);
  const answer = await desk.ask({ draft: true, xml });
  if (!answer) return;
  if (answer.xsd) {
    before = value("schema");
    fill("#schema", answer.xsd);
    $("#undo-draft").hidden = !before.trim();
  } else fill("#source", xml); // the draft came instead of a check, so check now
  tell(
    answer.xsd
      ? "Dit is een ontwerp, gemaakt van één voorbeeld. Dat je XML erdoor komt, zegt dus niets. Kijk na wat echt verplicht is, wat vaker mag en welke waarden kloppen."
      : (answer.problem ?? "Een ontwerp maken lukte niet. Misschien is de XML te groot."),
  );
});
$("#undo-draft").addEventListener("click", () => {
  fill("#schema", before);
  tell("");
});

// ---------- The story: two stamps ----------

const rules = $("#schema").defaultValue;
const neat = $("#desk-paper").textContent;
const breaks = {
  none: { paper: neat, says: "Twee stempels. Goede reis." },
  open: { paper: neat.replace("</van>", ""), says: "Het vak ‘van’ gaat nooit dicht. Waar het ophoudt, is niet te zeggen. Het regelblad blijft in de la." },
  and: { paper: neat.replace("Groningen", "M&M"), says: "In XML begint & een code, zoals &lt; voor <. Een losse & maakt het formulier stuk. Schrijf M&amp;M en het mag wel." },
  class: { paper: neat.replace('"2"', '"3"'), says: "Het formulier is heel. Maar op het regelblad staan alleen klasse 1 en 2." },
  date: { paper: neat.replace("2026-12-21", "21-12-2026"), says: "Voor een mens prima te lezen. Het regelblad wil jaar-maand-dag, zodat niemand dag en maand verwisselt." },
  gone: { paper: neat.replace(/.*<naar>.*\n/, ""), says: "Alles wat er staat is heel. Alleen het regelblad ziet dat er iets ontbreekt: na ‘van’ hoort ‘naar’ te komen." },
};
const clerk = new Desk();
function stamp(id, state, text) {
  $(`#${id}`).dataset.state = state;
  $(`#${id} span`).textContent = text;
}
// The real check decides about the stamps; only the explanation was written beforehand.
$("#breaks").addEventListener("click", async (event) => {
  const button = event.target.closest("[data-break]");
  if (!button) return;
  const { paper, says } = breaks[button.dataset.break];
  $$("[data-break]").forEach((other) => other.setAttribute("aria-pressed", other === button));
  put("desk-paper", paper);
  stamp("stamp-form", "wait", "Even kijken…");
  stamp("stamp-rules", "wait", "Wacht op 1");
  put("desk-text", "Het loket kijkt ernaar.");
  const answer = await clerk.ask({ xml: paper, xsd: rules, indent: "" });
  if (!answer) return;
  const refused = refusalIn(answer);
  if (refused) return put("desk-text", refused);
  if (answer.mistakes) {
    stamp("stamp-form", "bad", "Niet goed gevormd");
    stamp("stamp-rules", "none", "Niet bekeken");
  } else {
    stamp("stamp-form", "ok", "Goed gevormd");
    stamp("stamp-rules", answer.schema.count ? "bad" : "ok", answer.schema.count ? "Niet geldig" : "Geldig");
  }
  put("desk-text", says);
});
