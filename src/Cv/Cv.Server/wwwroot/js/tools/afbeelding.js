import { $, download, dutch, put, run, value } from "../tool.js";
import { zip } from "../zip.js";
import { blobOf, bytesInWords, bytesOf, Problem, readPicture, resized, takeDrops } from "./afbeelding-decode.js";
import { readExif } from "./afbeelding-exif.js";
import { photo } from "./afbeelding-scene.js";
import { tellStory } from "./afbeelding-story.js";

const mostFiles = 100;
const webpLimit = 16383; // pixels, along a side
const tallest = 420; // pixels on the screen, for the preview
const extensions = { "image/png": "png", "image/jpeg": "jpg", "image/webp": "webp" };
const names = { "image/png": "PNG", "image/jpeg": "JPG", "image/webp": "WebP" };

/** What was picked: { file, name, old: { shown, width, height }, made: { blob, width, height }, told, problem }. */
let items = [];
let chosen = 0;

// ---------- Converting, one picture at a time ----------

/** What the form asks for; throws what is wrong with it. */
function settings() {
  const limit = (id, what) => {
    const field = $(`#${id}`);
    if (!field.validity.valid) throw new Problem(`Vul bij de grootste ${what} een heel getal vanaf 1 in, of laat het vak leeg.`);
    return Number(field.value) || Infinity;
  };
  return {
    type: value("type"),
    quality: Number(value("quality")) / 100,
    background: value("background"),
    maxWidth: limit("max-width", "breedte"),
    maxHeight: limit("max-height", "hoogte"),
  };
}

async function convert(item, { type, quality, background, maxWidth, maxHeight }) {
  const picture = await readPicture(item.file);
  try {
    item.old = { shown: picture.shown, width: picture.width, height: picture.height };
    item.vector = picture.vector;
    item.told ??= readExif(await bytesOf(item.file.slice(0, 200_000)));
    item.sample ??= sampleOf(picture);
    const scale = Math.min(1, maxWidth / picture.width, maxHeight / picture.height);
    const [width, height] = [picture.width, picture.height].map((side) => Math.max(1, Math.round(side * scale)));
    if (type === "image/webp" && Math.max(width, height) > webpLimit) {
      throw new Problem(`Een WebP kan hoogstens ${dutch(webpLimit)} pixels breed of hoog zijn. Kies een kleinere maat of een andere soort.`);
    }
    const canvas = resized(picture, width, height);
    if (type === "image/jpeg") {
      // Behind what is there already: a JPG knows no transparency, and would make it black.
      const paint = canvas.getContext("2d");
      paint.globalCompositeOperation = "destination-over";
      paint.fillStyle = background;
      paint.fillRect(0, 0, width, height);
    }
    item.made = { blob: await blobOf(canvas, type, quality), width, height };
  } finally {
    picture.close();
  }
}

/** The middle of the picture, small, for the story; null for a strip so long that it would take a huge canvas. */
function sampleOf(picture) {
  const [width, height] = [160, 112];
  const scale = Math.max(width / picture.width, height / picture.height);
  const [wide, high] = [picture.width, picture.height].map((side) => Math.round(side * scale));
  if (wide * high > 1_000_000) return null;
  const canvas = document.createElement("canvas");
  [canvas.width, canvas.height] = [width, height];
  const paint = canvas.getContext("2d");
  paint.fillStyle = "#fff";
  paint.fillRect(0, 0, width, height);
  paint.drawImage(resized(picture, wide, high), Math.round((width - wide) / 2), Math.round((height - high) / 2));
  return canvas;
}

let turn = 0;
let queue = Promise.resolve();
let timer;

/** Converts everything again, after a pause. A newer turn ends the one that is busy, at its next picture. */
function convertAll(pause) {
  const mine = ++turn;
  clearTimeout(timer);
  $("#save").disabled = true;
  let wanted;
  try {
    wanted = settings();
  } catch (problem) {
    put("problem", problem.message);
    return;
  }
  put("problem", "");
  timer = setTimeout(() => {
    queue = queue.then(() => convertEach(items, wanted, () => mine === turn));
  }, pause);
}

async function convertEach(list, wanted, isCurrent) {
  for (const [i, item] of list.entries()) {
    if (!isCurrent()) return;
    if (list.length > 1) put("save", `${dutch(i + 1)} van ${dutch(list.length)}…`);
    else if (!item.made) put("save", "Bezig…"); // many megapixels can take some seconds
    try {
      await convert(item, wanted);
      item.problem = "";
    } catch (error) {
      item.made = null;
      item.problem = error instanceof Problem ? error.message : "Dit plaatje omzetten lukte niet. Misschien is het te groot voor deze browser.";
    }
    if (!isCurrent()) return;
    showList();
    if (i === chosen) showChosen();
  }
  if (isCurrent()) finish();
}

// ---------- Showing it ----------

const pixels = ({ width, height }) => `${dutch(width)} × ${dutch(height)} pixels`;

/** How the sizes compare, honest when nothing was gained. */
function saving(before, after) {
  const part = after / before;
  if (part > 2) return `${dutch(part, { maximumFractionDigits: 1 })} keer zo groot`;
  const percent = Math.round(Math.abs(1 - part) * 100);
  if (!percent) return "vrijwel even groot";
  return `${percent}% ${part < 1 ? "kleiner" : "groter"}`;
}

let shown = [];
function showChosen() {
  const item = items[chosen];
  if (items.length === 1) put("problem", item.problem);
  $("#made").hidden = !item.made;
  if (!item.made) return;

  shown.forEach((address) => URL.revokeObjectURL(address));
  shown = [item.old.shown, item.made.blob].map((blob) => URL.createObjectURL(blob));
  [$("#before").src, $("#after").src] = shown;
  const { width, height } = item.made;
  $("#preview").style.aspectRatio = `${width} / ${height}`;
  $("#preview").style.maxWidth = `${Math.min(width, (tallest * width) / height)}px`;

  const [before, after] = [item.file.size, item.made.blob.size];
  put("old-bytes", bytesInWords(before));
  put("old-pixels", item.isExample ? `voorbeeld, ${pixels(item.old)}` : pixels(item.old));
  put("new-bytes", bytesInWords(after));
  put("new-pixels", `${names[item.made.blob.type]}, ${pixels(item.made)}`);
  const result = saving(before, after);
  put("saving", after > before && result !== "vrijwel even groot" ? `${result}. Het origineel is hier de betere keuze.` : `${result}.`);
  $("#saving").classList.toggle("ok", after < before);
  $("#notes").replaceChildren(
    ...notesOn(item).map((text) => {
      const note = document.createElement("li");
      note.textContent = text;
      return note;
    }),
  );
  if (item.sample) tellStory(item);
}

function notesOn({ file, vector, told, made }) {
  const { type } = made.blob;
  const notes = [];
  if (type !== value("type")) notes.push(`Deze browser kan geen ${names[value("type")]} maken en gaf een ${names[type]} terug. Met Chrome of Firefox lukt het wel, of kies JPG.`);
  if (vector) notes.push("Een SVG heeft geen pixels en blijft op elke maat scherp. Nu heeft hij ze wel. Bewaar het origineel dus ook.");
  if (file.type === "image/gif") notes.push("Beweegt deze GIF, dan blijft alleen het eerste beeld over.");
  const lost = [told.place && "de plek waar de foto is gemaakt", told.time && "het tijdstip", told.camera && `het toestel (${told.camera})`].filter(Boolean);
  if (lost.length) notes.push(`In het origineel staat ook ${lost.join(", ").replace(/, ([^,]*)$/, " en $1")}. In het nieuwe bestand niet meer.`);
  return notes;
}

function showList() {
  $("#file-list").hidden = items.length < 2;
  if (items.length < 2) return;
  $("#file-list").replaceChildren(
    ...items.map((item, i) => {
      const [row, button, name, sizes] = ["li", "button", "span", "span"].map((tag) => document.createElement(tag));
      button.type = "button";
      button.setAttribute("aria-pressed", i === chosen);
      button.dataset.item = i;
      name.textContent = item.name;
      sizes.className = item.problem ? "error" : "muted";
      sizes.textContent =
        item.problem || (item.made ? `${bytesInWords(item.file.size)} → ${bytesInWords(item.made.blob.size)}, ${saving(item.file.size, item.made.blob.size)}` : "wacht…");
      button.append(name, sizes);
      row.append(button);
      return row;
    }),
  );
}
$("#file-list").addEventListener("click", (event) => {
  const button = event.target.closest("[data-item]");
  if (!button) return;
  chosen = Number(button.dataset.item);
  showList();
  showChosen();
  $(`[data-item="${chosen}"]`).focus();
});

const sum = (numbers) => numbers.reduce((total, number) => total + number, 0);

function finish() {
  const done = items.filter(({ made }) => made);
  $("#save").disabled = !done.length;
  put("save", done.length > 1 ? `Bewaar ${dutch(done.length)} als zip` : `Bewaar als ${names[done[0]?.made.blob.type ?? value("type")]}`);
  $("#total").hidden = done.length < 2;
  if (done.length < 2) return;
  const [before, after] = [sum(done.map(({ file }) => file.size)), sum(done.map(({ made }) => made.blob.size))];
  put("total", `Samen ${bytesInWords(before)} → ${bytesInWords(after)}, ${saving(before, after)}.`);
}

// ---------- Saving ----------

/** The old name with the new ending. In a zip no two may be the same, also not for Windows, which ignores capitals. */
function fileName({ name, made }, taken) {
  const base = name.replace(/\.[^.]*$/, "").replace(/[\\/:*?"<>|\p{Cc}]+/gu, "-") || "afbeelding";
  const extension = extensions[made.blob.type];
  let result = `${base}.${extension}`;
  for (let i = 2; taken.has(result.toLowerCase()); i++) result = `${base}-${i}.${extension}`;
  taken.add(result.toLowerCase());
  return result;
}

$("#save").addEventListener("click", async () => {
  const done = items.filter(({ made }) => made);
  const taken = new Set();
  if (done.length === 1) return download(fileName(done[0], taken), done[0].made.blob);
  const files = [];
  for (const item of done) files.push({ name: fileName(item, taken), bytes: await bytesOf(item.made.blob) });
  download("afbeeldingen.zip", zip(files));
});

$("#split").addEventListener("input", (event) => {
  event.stopPropagation(); // nothing to convert again
  $("#preview").style.setProperty("--split", `${value("split")}%`);
});

// ---------- The start ----------

function take(files, isExample = false) {
  turn++; // whatever is busy, stops
  chosen = 0;
  items = files.slice(0, mostFiles).map((file) => ({ file, name: file.name, isExample, problem: "" }));
  $("#made").hidden = true;
  $("#total").hidden = true;
  showList();
}

takeDrops($("#tool"), $("#files"));
run((event) => {
  const type = value("type");
  $("#for-quality").hidden = type === "image/png";
  $("#for-background").hidden = type !== "image/jpeg";
  put("quality-name", value("quality"));
  const picked = event?.target.id === "files" && [...$("#files").files];
  if (picked && picked.length) take(picked);
  if (!items.length) return;
  convertAll(picked || !event ? 0 : 250);
  if (picked?.length > mostFiles) put("problem", `Je koos ${dutch(picked.length)} bestanden. Dit zijn de eerste ${mostFiles}; doe de rest daarna.`);
});

// Until there is a picture to convert, one made here.
const example = await blobOf(photo());
if (!items.length) {
  take([new File([example], "voorbeeld.png", { type: "image/png" })], true);
  convertAll(0);
}
