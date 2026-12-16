// The story below "Favicon maken": a shop with one suit in every size.
import { $, $$, checked, dutch, put, value } from "../tool.js";
import { readPicture } from "./afbeelding-decode.js";
import { drawPicture } from "./ico-draw.js";

/** The drawing for who asks for this size: that one, or else the next one up, or else the largest. */
export const nearest = (drawings, size) => drawings.find((drawing) => drawing.size >= size) ?? drawings.at(-1);

let icon;
/** Tells the story about the icon the tool made: { draw, drawings, bytes, places }. */
export function tellStory(made) {
  icon = made;
  serve();
  takeApart();
  mapFile();
  blur();
}

// ---------- The shop ----------

let asked = 24;
function serve() {
  const { drawings } = icon;
  for (const button of $$("[data-ask]")) button.setAttribute("aria-pressed", Number(button.dataset.ask) === asked);
  const { size } = nearest(drawings, asked);
  $("#rack").replaceChildren(
    ...drawings.map((drawing) => {
      const label = document.createElement("li");
      label.textContent = drawing.size === size ? `${drawing.size} ← deze` : drawing.size;
      label.className = drawing.size === size ? "taken" : "";
      return label;
    }),
  );
  put("served", answer(size));
}

function answer(size) {
  if (size === asked) return `Gevraagd: maat ${asked}. Die hangt er, en past precies.`;
  return size > asked
    ? `Gevraagd: maat ${asked}. Die hangt er niet. Maat ${size} gaat mee en wordt ingenomen, en dat kost scherpte.`
    : `Gevraagd: maat ${asked}. Zo groot hangt er niets. Maat ${size} wordt opgerekt, en dat zie je.`;
}
for (const button of $$("[data-ask]")) {
  button.addEventListener("click", () => {
    asked = Number(button.dataset.ask);
    serve();
  });
}

// ---------- The bytes ----------

const hexOf = (bytes) => [...bytes].map((byte) => byte.toString(16).padStart(2, "0")).join(" ");
const ranges = { kind: [0, 4], count: [4, 6], size: [6, 8], colours: [8, 14], place: [14, 22] };

/** The head of the file and the label of its first drawing. */
function takeApart() {
  const { drawings, bytes, places } = icon;
  const [{ size, bytes: drawing }] = drawings;
  for (const [key, range] of Object.entries(ranges)) $(`[data-part="${key}"]`).textContent = hexOf(bytes.slice(...range));
  const explain = (key, text) => ($(`[data-explains="${key}"]`).lastChild.textContent = ` ${text}`);
  explain(
    "count",
    drawings.length === 1 ? "Er zit 1 tekening in, dus er volgt 1 kaartje." : `Er zitten ${drawings.length} tekeningen in, dus er volgen ${drawings.length} kaartjes. Dit is het eerste.`,
  );
  explain(
    "size",
    size === 256
      ? "Breedte en hoogte, elk in één byte. Daarin past hoogstens 255. Voor 256 is daarom afgesproken dat er een 0 staat."
      : `Breedte en hoogte. Dit zijn hexadecimale getallen: ${size.toString(16)} is bij ons ${size}.`,
  );
  explain("place", `De tekening is ${dutch(drawing.length)} bytes groot en begint bij byte ${dutch(places[0])}. Het laagste stukje van een getal staat hier voorop.`);
}

/** The whole file as a strip, and a list to go with it. */
function mapFile() {
  const { drawings, places } = icon;
  const pieces = [
    { name: "Naambordje en kaartjes", start: 0, length: places[0] },
    ...drawings.map(({ size, bytes }, i) => ({ name: `Tekening van ${size}`, start: places[i], length: bytes.length })),
  ];
  $("#file-strip").replaceChildren(
    ...pieces.map(({ length }) => {
      const piece = document.createElement("i");
      piece.style.flexGrow = length;
      return piece;
    }),
  );
  $("#file-pieces").replaceChildren(
    ...pieces.map(({ name, start, length }) => {
      const [row, title, about] = ["li", "b", "span"].map((tag) => document.createElement(tag));
      title.textContent = name;
      about.textContent = `vanaf byte ${dutch(start)}, ${dutch(length)} bytes`;
      row.append(title, about);
      return row;
    }),
  );
}

// ---------- From 256 to 16 ----------

const full = 256;
const steps = [16, 24, 32, 48, 64, 128, full];
let subject = "busy";
/** The two drawings of the story, as pictures. */
const pictures = {};

async function blur() {
  for (const button of $$("[data-subject]")) button.setAttribute("aria-pressed", button.dataset.subject === subject);
  if (subject !== "own" && !pictures[subject]) {
    const svg = new XMLSerializer().serializeToString($(`#${subject}-icon svg`));
    pictures[subject] = await readPicture(new File([svg], "icon.svg", { type: "image/svg+xml" }));
  }
  const size = steps[value("blur-size")];
  const sloppy = checked("blur-sloppy");
  const large = subject === "own" ? icon.draw(full) : drawPicture(pictures[subject], full, false);
  const small = sloppy ? onePixelOfEach(large, size) : drawPicture({ source: large, width: full, height: full, vector: false }, size, false);
  small.setAttribute("role", "img");
  small.setAttribute("aria-label", `De tekening met ${size} bij ${size} pixels, uitvergroot`);
  $("#blurred").replaceChildren(small);
  put("blur-name", `${size} × ${size}`);
  put("blur-text", sizeInWords(size, sloppy));
}

/** Takes one pixel of every group and forgets the others. */
function onePixelOfEach(large, size) {
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = size;
  const paint = canvas.getContext("2d");
  paint.imageSmoothingEnabled = false;
  paint.drawImage(large, 0, 0, size, size);
  return canvas;
}

function sizeInWords(size, sloppy) {
  if (size === full) return "Dit is de hele tekening: 65.536 pixels.";
  const step = full / size;
  const group = `${Number.isInteger(step) ? "" : "ongeveer "}${dutch(Math.round(step ** 2))}`;
  if (sloppy) return `Van ${group} pixels blijft er één over, en de rest telt niet mee. Wat toevallig naast die ene pixel valt, is weg.`;
  const line = step > 4 ? `nog maar ${dutch(400 / step, { maximumFractionDigits: 0 })}% van een pixel` : "nog minstens een hele pixel";
  return `Elke pixel is het gemiddelde van ${group} oude. Een lijntje dat 4 pixels dik was, vult nu ${line}.`;
}

$("#blur-size").addEventListener("input", blur);
$("#blur-sloppy").addEventListener("input", blur);
for (const button of $$("[data-subject]")) {
  button.addEventListener("click", () => {
    subject = button.dataset.subject;
    blur();
  });
}

// What only works with a script, shows only with one.
$$("[data-live]").forEach((part) => (part.hidden = false));
