import { $, $$, checked, download, dutch, put, run, value, wholeNumber } from "../tool.js";
import { readCsv, textOf } from "../csv.js";
import { zip } from "../zip.js";
import qrcode from "../qrcode-generator.js";
import { damageOf, headerBits, mapOf, mostBytes, versionFor } from "./qr-code-map.js";

const bytesOf = (text) => [...new TextEncoder().encode(text)];
qrcode.stringToBytes = bytesOf;

const quiet = 4; // the white edge around a code, in squares: what the standard asks for

// ---------- The tool ----------

/** The code as the library makes it, with the map of where everything is. */
function make(text, level) {
  const code = qrcode(0, level);
  code.addData(text);
  code.make();
  const size = code.getModuleCount();
  return { text, level, size, dark: (x, y) => code.isDark(y, x), map: mapOf((size - 17) / 4, level) };
}

function wifi(name, password) {
  const escape = (text) => text.replace(/([\\;,:"])/g, "\\$1");
  return `WIFI:T:${password ? "WPA" : "nopass"};S:${escape(name)};P:${escape(password)};;`;
}

/** The text for the code, or what is wrong with it. */
function read() {
  const isWifi = value("kind") === "wifi";
  if (isWifi ? !value("network") : !value("content")) {
    return { problem: isWifi ? "Vul de naam van het netwerk in." : "Vul een link of tekst in." };
  }
  const text = isWifi ? wifi(value("network"), value("password")) : value("content");
  const [length, most] = [bytesOf(text).length, mostBytes(value("level"))];
  if (length <= most) return { text };
  const advice = value("level") === "L" ? "Kort de tekst in." : "Kort de tekst in of kies minder foutcorrectie.";
  return { problem: `Deze tekst is te lang: ${dutch(length)} bytes, en er passen er hoogstens ${dutch(most)} in. ${advice}` };
}

/** The squares that pass the test as one path, a stroke for every row of neighbours. */
function path(size, test) {
  let d = "";
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const start = x;
      while (x < size && test(x, y)) x++;
      if (x > start) d += `M${start} ${y}h${x - start}v1h-${x - start}z`;
    }
  }
  return d;
}

const frame = (size) => `${-quiet} ${-quiet} ${size + 2 * quiet} ${size + 2 * quiet}`;
const draw = (selector, d) => $(selector).setAttribute("d", d);

let current;

function svgOf({ size, dark }) {
  const box = `M${-quiet} ${-quiet}h${size + 2 * quiet}v${size + 2 * quiet}H${-quiet}z`;
  const svg =
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${frame(size)}" shape-rendering="crispEdges">` +
    `<path fill="#fff" d="${box}"/><path d="${path(size, dark)}"/></svg>`;
  return new Blob([svg], { type: "image/svg+xml" });
}

function pngOf({ size, dark }) {
  const width = size + 2 * quiet;
  const scale = Math.ceil(1024 / width); // whole pixels per square keep the edges sharp
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = width * scale;
  const paint = canvas.getContext("2d");
  paint.fillStyle = "#fff";
  paint.fillRect(0, 0, canvas.width, canvas.height);
  paint.fillStyle = "#000";
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) if (dark(x, y)) paint.fillRect((x + quiet) * scale, (y + quiet) * scale, scale, scale);
  }
  return new Promise((done) => canvas.toBlob(done));
}

const saveButtons = { svg: $("#save-svg"), png: $("#save-png") };
for (const [type, button] of Object.entries(saveButtons)) {
  const fileOf = type === "svg" ? svgOf : pngOf;
  button.addEventListener("click", async () => {
    if (value("kind") !== "csv") return download(`qr-code.${type}`, await fileOf(current));
    // What is on the screen now, whatever changes while this runs.
    const [codes, level] = [batch.codes, value("level")];
    const files = [];
    $$("button", button.parentElement).forEach((each) => (each.disabled = true));
    for (const { name, text } of codes) {
      // Now and then a moment for the page itself.
      if (files.length % 20 === 0) {
        button.textContent = `${dutch(files.length)} van ${dutch(codes.length)}…`;
        await new Promise((next) => setTimeout(next));
      }
      const blob = await fileOf(make(text, level));
      files.push({ name: `${name}.${type}`, bytes: new Uint8Array(await blob.arrayBuffer()) });
    }
    download("qr-codes.zip", zip(files));
    $$("button", button.parentElement).forEach((each) => (each.disabled = false));
    nameButtons();
  });
}

function nameButtons() {
  const many = value("kind") === "csv" && batch.codes.length;
  for (const [type, button] of Object.entries(saveButtons)) {
    if (button.disabled) continue; // busy, and telling how far
    button.textContent = many ? `Alle ${dutch(many)} als ${type.toUpperCase()}` : `Bewaar als ${type.toUpperCase()}`;
  }
}

// ---------- Many at once, from a CSV ----------

const mostRows = 1000;
/** The rows of the file, the codes they make, and what is wrong. */
const batch = { rows: [], codes: [], problem: "" };
const looksLikeLink = (cell) => /^(https?:\/\/|www\.)/i.test((cell ?? "").trim());

$("#csv").addEventListener("change", async () => {
  const file = $("#csv").files[0];
  batch.rows = [];
  batch.problem = "";
  if (file) {
    // An Excel workbook is a zip, and that is no text.
    if (/\.(xlsx?|ods|numbers)$/i.test(file.name)) batch.problem = "Dit is een rekenblad. Bewaar het eerst als CSV en kies dat bestand.";
    else if (file.size > 5_000_000) batch.problem = "Dit bestand is groter dan 5 MB. Splits het in kleinere stukken.";
    else batch.rows = readCsv(await textOf(file)).map((cells, i) => ({ number: i + 1, cells })).filter(({ cells }) => cells.some((cell) => cell.trim()));
    if (!batch.problem && !batch.rows.length) batch.problem = "Er staat niets in dit bestand.";
  }
  if (batch.rows.length) {
    const [first, second = first] = batch.rows.map(({ cells }) => cells);
    $("#csv-header").checked = batch.rows.length > 1 && !first.some(looksLikeLink);
    nameColumns(
      Math.max(0, second.findIndex(looksLikeLink)),
      $("#csv-header").checked ? first.findIndex((cell) => /naam|name|titel|title/i.test(cell)) : -1,
    );
  }
  $("#row").value = 1;
  show();
});

function nameColumns(content = Number(value("csv-content")), name = Number(value("csv-name"))) {
  const width = Math.max(...batch.rows.map(({ cells }) => cells.length));
  const columns = Array.from({ length: width }, (_, i) => {
    const title = checked("csv-header") && batch.rows[0].cells[i]?.trim();
    return new Option(title || `Kolom ${i + 1}`, i);
  });
  $("#csv-content").replaceChildren(...columns);
  $("#csv-name").replaceChildren(new Option("Genummerd", -1), ...columns.map((option) => option.cloneNode(true)));
  $("#csv-content").value = content;
  $("#csv-name").value = name;
}
$("#csv-header").addEventListener("change", () => nameColumns());

/** A name every system takes, and no other file has. */
function fileName(wanted, number, taken) {
  const clean = wanted
    .replace(/[\\/:*?"<>|\p{Cc}]+/gu, "-")
    .slice(0, 80)
    .replace(/^[\s.-]+|[\s.-]+$/g, "");
  const base = clean || `qr-${String(number).padStart(4, "0")}`;
  let name = base;
  for (let i = 2; taken.has(name.toLowerCase()); i++) name = `${base}-${i}`;
  taken.add(name.toLowerCase());
  return name;
}

function readBatch() {
  batch.codes = [];
  if (!batch.rows.length) return batch.problem;
  const rows = checked("csv-header") ? batch.rows.slice(1) : batch.rows;
  if (!rows.length) return "Onder de kolomnamen staan geen rijen.";
  if (rows.length > mostRows) return `Dit bestand heeft ${dutch(rows.length)} rijen, en het kunnen er hoogstens ${dutch(mostRows)} tegelijk zijn.`;
  const most = mostBytes(value("level"));
  const [empty, long, taken] = [[], [], new Set()];
  for (const { number, cells } of rows) {
    const text = (cells[value("csv-content")] ?? "").trim();
    if (!text) empty.push(number);
    else if (bytesOf(text).length > most) long.push(number);
    else batch.codes.push({ text, name: fileName(cells[value("csv-name")] ?? "", batch.codes.length + 1, taken) });
  }
  const list = (numbers) =>
    `${numbers.length === 1 ? "rij" : "rijen"} ${numbers.slice(0, 5).join(", ")}${numbers.length > 5 ? ` en nog ${dutch(numbers.length - 5)}` : ""}`;
  const skipped = [empty.length && `niets ingevuld in ${list(empty)}`, long.length && `te lange tekst in ${list(long)}`].filter(Boolean);
  return skipped.length ? `Overgeslagen: ${skipped.join(", en ")}.` : "";
}

// ---------- The story, about the code above ----------

function tellStory() {
  takeApart();
  $("#which").max = [...current.text].length - 1;
  findLetter();
  stain.level = current.level;
  spill();
}

const explain = (key, text) => ($(`[data-explains="${key}"]`).lastChild.textContent = ` ${text}`);

function takeApart() {
  const { size, dark, map } = current;
  $("#parts").setAttribute("viewBox", frame(size));
  for (const part of ["data", "find", "align", "time", "format"]) {
    draw(
      `[data-part="${part}"] .area`,
      path(size, (x, y) => map.partOf(x, y) === part),
    );
    draw(
      `[data-part="${part}"] .dark`,
      path(size, (x, y) => map.partOf(x, y) === part && dark(x, y)),
    );
  }
  explain(
    "align",
    map.version === 1
      ? "Jouw code is zo klein dat hij er geen nodig heeft. Een grotere code krijgt er een of meer, om recht te rekenen wat scheef of bol staat."
      : `Een extra punt om op te richten. Hiermee rekent je telefoon recht wat scheef of bol staat.${map.version >= 7 ? " Een grote code zoals die van jou heeft er meer." : ""}`,
  );
  explain(
    "format",
    `Hier staat hoeveel reserve de code heeft en welk patroon eroverheen ligt. Het staat er twee keer, voor als er iets beschadigd is.${map.version >= 7 ? " Bij een code van dit formaat staat de grootte er ook bij." : ""}`,
  );
}

const names = { " ": "spatie", "\n": "nieuwe regel", "\t": "tab" };

/** Shows the eight squares of every byte of one character. */
function findLetter() {
  const { size, dark, map, text } = current;
  const characters = [...text];
  const at = Number(value("which"));
  const bytes = bytesOf(characters[at]);
  const before = bytesOf(characters.slice(0, at).join("")).length;
  const cells = bytes.flatMap((_, i) =>
    Array.from({ length: 8 }, (_, bit) => map.cellOfBit(headerBits(map.version) + (before + i) * 8 + bit)),
  );
  const chosen = new Set(cells.map(String));
  const isChosen = (x, y) => chosen.has(`${x},${y}`);

  $("#letters").setAttribute("viewBox", frame(size));
  draw(
    "#letters .rest",
    path(size, (x, y) => dark(x, y) && !isChosen(x, y)),
  );
  draw("#letters .area", path(size, isChosen));
  draw(
    "#letters .dark",
    path(size, (x, y) => dark(x, y) && isChosen(x, y)),
  );

  const bits = bytes.map((byte) => byte.toString(2).padStart(8, "0"));
  put("letter", names[characters[at]] ?? characters[at]);
  put(
    "letter-text",
    bytes.length === 1
      ? `Dit is nummer ${bytes[0]}. In nullen en enen: ${bits[0]}.`
      : `Dit teken is te bijzonder voor één nummer en krijgt er ${bytes.length}: ${bytes.join(", ")}.`,
  );
  $("#bits").replaceChildren(
    ...[...bits.join("")].map((bit, i) => {
      const square = document.createElement("i");
      const isDark = dark(...cells[i]);
      square.textContent = bit;
      square.classList.toggle("dark", isDark);
      square.classList.toggle("flipped", isDark !== (bit === "1"));
      return square;
    }),
  );
}
$("#which").addEventListener("input", findLetter);

const stain = { x: 0.5, y: 0.5, level: "M" };
const places = { middle: [0.5, 0.5], low: [0.74, 0.74], corner: [0.1, 0.1] };

function spill() {
  stain.radius = Number(value("stain-size")) / 200;
  const length = bytesOf(current.text).length;
  for (const button of $$("[data-level]")) {
    const version = versionFor(length, button.dataset.level);
    const damage = version && damageOf(mapOf(version, button.dataset.level), stain);
    button.disabled = !version;
    button.setAttribute("aria-pressed", button.dataset.level === stain.level);
    button.lastElementChild.className = damage?.readable ? "ok" : "lost";
    button.lastElementChild.textContent = !version
      ? "tekst past niet"
      : damage.readable
        ? "genoeg reserve"
        : damage.corner
          ? "hoek geraakt"
          : "te weinig reserve";
  }

  const { size, dark, map } = stain.level === current.level ? current : make(current.text, stain.level);
  $("#stained").setAttribute("viewBox", frame(size));
  draw("#stained .dark", path(size, dark));
  const circle = $("#stained circle");
  circle.setAttribute("cx", stain.x * size);
  circle.setAttribute("cy", stain.y * size);
  circle.setAttribute("r", stain.radius * size);
  put("stain-text", verdict(map, damageOf(map, stain)));
}

function verdict(map, damage) {
  const hit = `De vlek raakt ${damage.bytes} van de ${dutch(map.dealt.length)} bytes.`;
  if (damage.corner)
    return `${hit} Maar hij zit ook op een hoekvierkant, en daar bestaat geen reserve voor. Grote kans dat een camera de code niet meer vindt.`;
  const sum =
    map.blockCount === 1
      ? `De reserve herstelt er hoogstens ${map.repairs}.`
      : `Die zijn verdeeld over ${map.blockCount} blokken. Elk blok herstelt er hoogstens ${map.repairs}, en het ergst geraakte mist er ${damage.worst}.`;
  if (damage.readable) return `${hit} ${sum} De rekensom komt uit: de tekst is terug te halen.`;
  return damage.worst > map.repairs
    ? `${hit} ${sum} Dat is te veel. Misschien heb je geluk, maar reken er niet op.`
    : `${hit} ${sum} Dat zou genoeg zijn, maar het etiket is op beide plekken onleesbaar.`;
}

$("#stain-size").addEventListener("input", spill);
for (const button of $$("[data-level]")) {
  button.addEventListener("click", () => {
    stain.level = button.dataset.level;
    spill();
  });
}
for (const button of $$("[data-place]")) {
  button.addEventListener("click", () => {
    [stain.x, stain.y] = places[button.dataset.place];
    spill();
  });
}
// The buttons do the same for who has no mouse.
$("#stained").addEventListener("click", (event) => {
  const box = $("#stained").getBoundingClientRect();
  const width = $("#stained").viewBox.baseVal.width;
  const along = (pixels, length) => Math.min(1, Math.max(0, ((pixels / length) * width - quiet) / (width - 2 * quiet)));
  stain.x = along(event.clientX - box.left, box.width);
  stain.y = along(event.clientY - box.top, box.height);
  spill();
});

// Last, because the first run tells the story too.
function show() {
  const kind = value("kind");
  for (const each of ["text", "wifi", "csv"]) $(`#for-${each}`).hidden = each !== kind;

  let text, problem;
  if (kind === "csv") {
    $("#csv-columns").hidden = !batch.rows.length;
    problem = readBatch();
    const at = wholeNumber("row", 1, batch.codes.length || 1);
    text = batch.codes[at - 1]?.text;
    $("#row").max = batch.codes.length;
    put("row-label", `Voorbeeld, 1 tot en met ${dutch(batch.codes.length)}`);
  } else {
    ({ text, problem } = read());
  }
  $("#for-row").hidden = kind !== "csv";
  nameButtons();
  put("problem", problem ?? "");
  $("#made").hidden = !text;
  if (!text) return;

  current = make(text, value("level"));
  $("#code").setAttribute("viewBox", frame(current.size));
  draw("#code-dark", path(current.size, current.dark));
  const length = bytesOf(text).length;
  const size = `${current.size} bij ${current.size} vakjes, ${dutch(length)} ${length === 1 ? "byte" : "bytes"} tekst`;
  put("summary", kind === "csv" ? `${text.length > 80 ? `${text.slice(0, 80)}…` : text} (${size})` : size);
  tellStory();
}
run(show);
