import { $, $$, download, dutch, put, run, value } from "../tool.js";
import { zip } from "../zip.js";
import { blobOf, bytesInWords, bytesOf, isSvg, Problem, readPicture, takeDrops } from "./afbeelding-decode.js";
import { drawLetters, drawPicture, fontReady, onColour, showsThrough, shrunk } from "./ico-draw.js";
import { icoOf } from "./ico-file.js";
import { nearest, tellStory } from "./ico-story.js";

const presets = { site: [16, 32, 48], windows: [16, 24, 32, 48, 256] };
const sizeBoxes = $$('[name="size"]');

/** The picture that was picked: { file, picture, isExample }, or { problem }. */
let source;
/** What the form makes now: { draw, drawApple, drawings: [{ size, canvas, bytes }], bytes, places }. */
let current;

// ---------- Reading the form ----------

const charactersOf = (text) => (Intl.Segmenter ? [...new Intl.Segmenter("nl").segment(text)].map(({ segment }) => segment) : [...text]);

/** How to draw the icon at a size, and for the home screen of an iPhone; throws what is wrong with the form. */
function brushes() {
  if (value("kind") === "picture") {
    if (source.problem) throw new Problem(source.problem);
    const draw = (size, part) => drawPicture(source.picture, size, value("fit") === "crop", part);
    const drawApple = (size) => {
      const full = draw(size);
      // With nothing behind it, it gets some air as well: the phone cuts off the corners.
      return onColour(showsThrough(full) ? draw(size, 0.8) : full, value("apple-background"));
    };
    return { draw, drawApple };
  }
  const text = value("letters").trim();
  const length = charactersOf(text).length;
  if (!length) throw new Problem("Typ een of twee letters, of een emoji.");
  if (length > 2) throw new Problem(`Dit zijn ${dutch(length)} tekens. Meer dan twee zijn op 16 pixels niet te lezen.`);
  const look = { text, shape: value("shape"), background: value("background"), colour: value("colour") };
  return { draw: (size) => drawLetters(look, size), drawApple: (size) => onColour(drawLetters({ ...look, shape: "square" }, size), look.background) };
}

async function make() {
  const brush = brushes();
  const sizes = sizeBoxes.filter((box) => box.checked).map((box) => Number(box.value));
  if (!sizes.length) throw new Problem("Kies minstens één formaat.");
  const drawings = [];
  for (const size of sizes) {
    const canvas = brush.draw(size);
    drawings.push({ size, canvas, bytes: await bytesOf(await blobOf(canvas)) });
  }
  return { ...brush, drawings, ...icoOf(drawings) };
}

// ---------- Showing it ----------

function copyOf(canvas) {
  const copy = document.createElement("canvas");
  [copy.width, copy.height] = [canvas.width, canvas.height];
  copy.getContext("2d").drawImage(canvas, 0, 0);
  return copy;
}

function show() {
  const { drawings, bytes } = current;
  $("#sizes").replaceChildren(
    ...drawings.map(({ size, canvas }) => {
      const [figure, caption] = ["figure", "figcaption"].map((tag) => document.createElement(tag));
      canvas.style.width = `${size}px`;
      caption.textContent = size;
      figure.append(canvas, caption);
      return figure;
    }),
  );
  // As a browser does: 16 pixels, or twice that on a sharp screen.
  const onTab = nearest(drawings, 16 * Math.ceil(devicePixelRatio));
  for (const place of $$(".tab-icon")) place.replaceChildren(copyOf(onTab.canvas));
  for (const name of $$(".tab-name")) name.textContent = siteName();
  put("ico-size", `${drawings.length} ${drawings.length === 1 ? "formaat" : "formaten"} in één bestand, samen ${bytesInWords(bytes.length)}.`);
  put("note", noteOn(drawings));
  put("html-lines", htmlLines());
  tellStory(current);
}

function noteOn(drawings) {
  if (value("kind") !== "picture") return "";
  const { picture, isExample } = source;
  if (isExample) return "Dit is een voorbeeld, tot je zelf een plaatje kiest.";
  const side = value("fit") === "crop" ? Math.min(picture.width, picture.height) : Math.max(picture.width, picture.height);
  const largest = drawings.at(-1).size;
  return !picture.vector && side < largest
    ? `Je plaatje is ${dutch(picture.width)} × ${dutch(picture.height)} pixels. Het formaat ${largest} is daarvan opgerekt en wordt wazig.`
    : "";
}

const siteName = () => value("site-name").trim() || "Mijn site";
const svgFile = () => (value("kind") === "picture" && isSvg(source.file) ? source.file : null);

function htmlLines() {
  const sizes = current.drawings.map(({ size }) => `${size}x${size}`).join(" ");
  return [
    // With an .svg beside it, Chrome takes the .ico as soon as that one seems to fit better. "32x32" prevents it.
    `<link rel="icon" href="/favicon.ico" sizes="${svgFile() ? "32x32" : sizes}">`,
    svgFile() && '<link rel="icon" href="/icon.svg" type="image/svg+xml">',
    '<link rel="apple-touch-icon" href="/apple-touch-icon.png">',
    '<link rel="manifest" href="/manifest.webmanifest">',
  ]
    .filter(Boolean)
    .join("\n");
}

// ---------- Saving ----------

$("#save-ico").addEventListener("click", () => download("favicon.ico", new Blob([current.bytes], { type: "image/x-icon" })));

$("#save-zip").addEventListener("click", async () => {
  const { draw, drawApple, bytes } = current;
  const png = async (name, canvas) => ({ name, bytes: await bytesOf(await blobOf(canvas)) });
  const text = (name, content) => ({ name, bytes: new TextEncoder().encode(content) });
  const manifest = {
    name: siteName(),
    icons: [192, 512].map((size) => ({ src: `/icon-${size}.png`, sizes: `${size}x${size}`, type: "image/png" })),
  };
  const svg = svgFile();
  const files = [
    { name: "favicon.ico", bytes },
    await png("apple-touch-icon.png", drawApple(180)),
    await png("icon-192.png", draw(192)),
    await png("icon-512.png", draw(512)),
    svg && { name: "icon.svg", bytes: await bytesOf(svg) },
    text("manifest.webmanifest", `${JSON.stringify(manifest, null, 2)}\n`),
    text("in-je-head.html", `${htmlLines()}\n`),
  ];
  download("iconen.zip", zip(files.filter(Boolean)));
});

// ---------- The start ----------

let loading = Promise.resolve();
function load(file, isExample = false) {
  loading = loading.then(async () => {
    source?.picture?.close();
    try {
      source = { file, picture: shrunk(await readPicture(file)), isExample };
    } catch (error) {
      source = { file, problem: error instanceof Problem ? error.message : "Dit plaatje is te groot voor deze browser." };
    }
  });
}

let turn = 0;
async function refresh() {
  const mine = ++turn;
  $("#made").setAttribute("aria-busy", true);
  await loading;
  // Dragging over a colour asks for dozens a second; only the last one counts.
  await new Promise((next) => setTimeout(next, 40));
  if (mine !== turn) return;
  let [made, problem] = [null, ""];
  try {
    made = await make();
  } catch (error) {
    problem = error instanceof Problem ? error.message : "Hiervan kan je browser geen icoon maken.";
  }
  if (mine !== turn) return;
  put("problem", problem);
  $("#made").hidden = !made;
  if (made) {
    current = made;
    show();
  }
  $("#made").setAttribute("aria-busy", false);
}

for (const button of $$("[data-preset]")) {
  button.addEventListener("click", () => {
    for (const box of sizeBoxes) box.checked = presets[button.dataset.preset].includes(Number(box.value));
    refresh();
  });
}
takeDrops($("#tool"), $("#file"));
// The simple drawing from the story, until there is a picture.
load(new File([new XMLSerializer().serializeToString($("#simple-icon svg"))], "voorbeeld.svg", { type: "image/svg+xml" }), true);
loading = loading.then(fontReady);

run((event) => {
  const [picked] = event?.target.id === "file" ? $("#file").files : [];
  if (picked) {
    $("#kind").value = "picture"; // dropped or pasted while the letters were open
    load(picked);
  }
  for (const kind of ["picture", "letters"]) $(`#for-${kind}`).hidden = value("kind") !== kind;
  refresh();
});
