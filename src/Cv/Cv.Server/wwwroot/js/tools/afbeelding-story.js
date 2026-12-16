// The story below "Afbeelding omzetten": the suitcase, the blocks of JPG, and which format packs best.
import { $, $$, dutch, put, value } from "../tool.js";
import { squeeze, stepsFor } from "./afbeelding-dct.js";
import { blobOf, bytesInWords } from "./afbeelding-decode.js";
import { drawing, photo } from "./afbeelding-scene.js";

/** Tells the story about this picture: { file, old, made, sample }. */
export function tellStory({ file, old, made, sample }) {
  const spread = old.width * old.height * 3;
  put("pile-name", `Jouw plaatje: ${dutch(old.width)} × ${dutch(old.height)} pixels, met drie getallen per pixel`);
  const most = Math.max(spread, file.size, made.blob.size);
  for (const [key, bytes] of Object.entries({ spread, packed: file.size, repacked: made.blob.size })) {
    const row = $(`#pile [data-bar="${key}"]`);
    $("b", row).textContent = bytesInWords(bytes);
    $("i", row).style.width = `${(bytes / most) * 100}%`;
  }
  if (sample !== blocks.canvas) readShades(sample);
}

// ---------- What JPG leaves at home ----------

const blocks = { canvas: null, shades: null, across: 0, down: 0, at: 0 };

/** The sample in shades of grey, as the eye weighs the colours and as JPG does it. */
function readShades(canvas) {
  const { width, height } = canvas;
  const { data } = canvas.getContext("2d").getImageData(0, 0, width, height);
  const shades = Array.from({ length: width * height }, (_, i) => Math.round(0.299 * data[i * 4] + 0.587 * data[i * 4 + 1] + 0.114 * data[i * 4 + 2]));
  Object.assign(blocks, { canvas, shades, across: width / 8, down: height / 8 });
  paintGrey("#grey-before", shades);
  blocks.at = byUnrest()[Math.floor(blocks.across * blocks.down * 0.9)];
  showBlocks();
}

const pixelsOf = (number) => {
  const [left, top] = [(number % blocks.across) * 8, Math.floor(number / blocks.across) * 8];
  return Array.from({ length: 64 }, (_, i) => (top + (i >> 3)) * blocks.across * 8 + left + (i & 7));
};
const shadesOf = (number) => pixelsOf(number).map((at) => blocks.shades[at]);

/** The numbers of the blocks, from the calmest to the busiest. */
function byUnrest() {
  const unrest = Array.from({ length: blocks.across * blocks.down }, (_, number) => {
    const shades = shadesOf(number);
    const average = shades.reduce((sum, shade) => sum + shade, 0) / 64;
    return shades.reduce((sum, shade) => sum + (shade - average) ** 2, 0);
  });
  return [...unrest.keys()].sort((a, b) => unrest[a] - unrest[b]);
}

function paintGrey(selector, shades) {
  const paint = $(selector).getContext("2d");
  const image = paint.createImageData(blocks.across * 8, blocks.down * 8);
  shades.forEach((shade, i) => image.data.set([shade, shade, shade, 255], i * 4));
  paint.putImageData(image, 0, 0);
}

function showBlocks() {
  const quality = Number(value("block-quality"));
  const steps = stepsFor(quality);
  const after = new Array(blocks.shades.length);
  let zeros = 0;
  let picked;
  for (let number = 0; number < blocks.across * blocks.down; number++) {
    const made = squeeze(shadesOf(number), steps);
    pixelsOf(number).forEach((at, i) => (after[at] = made.pixels[i]));
    zeros += made.kept.filter((height) => !height).length;
    if (number === blocks.at) picked = made;
  }
  paintGrey("#grey-after", after);
  for (const marker of $$(".block-marker")) {
    marker.style.left = `${((blocks.at % blocks.across) / blocks.across) * 100}%`;
    marker.style.top = `${(Math.floor(blocks.at / blocks.across) / blocks.down) * 100}%`;
  }

  const before = shadesOf(blocks.at);
  fill("#block-before", before, shadeCell);
  fill("#block-after", picked.pixels, shadeCell);
  fill("#block-numbers", picked.kept, (cell, number) => {
    cell.textContent = dutch(number);
    cell.className = number ? "" : "nothing";
  });
  put("block-quality-name", quality);
  const left = picked.kept.filter(Boolean).length;
  const off = before.reduce((sum, shade, i) => sum + Math.abs(shade - picked.pixels[i]), 0) / 64;
  put(
    "block-text",
    `In dit blokje ${left === 1 ? "blijft 1 van de 64 getallen" : `blijven ${left} van de 64 getallen`} over. De pixels wijken gemiddeld ${dutch(off, { maximumFractionDigits: 1 })} af, op een schaal van 0 tot 255. ` +
      `In het hele plaatje is ${dutch((zeros / blocks.shades.length) * 100, { maximumFractionDigits: 0 })}% van de getallen nul.`,
  );
}

const shadeCell = (cell, shade) => (cell.style.background = `rgb(${shade} ${shade} ${shade})`);
const fill = (selector, values, show) => $$("i", $(selector)).forEach((cell, i) => show(cell, values[i]));

$("#block-quality").addEventListener("input", showBlocks);
for (const button of $$("[data-block]")) {
  button.addEventListener("click", () => {
    const order = byUnrest();
    blocks.at = order[button.dataset.block === "calm" ? 0 : order.length - 1];
    showBlocks();
  });
}
// The buttons do the same for who has no mouse.
for (const canvas of $$("#grey-before, #grey-after")) {
  canvas.addEventListener("click", (event) => {
    const box = canvas.getBoundingClientRect();
    const along = (pixels, length, count) => Math.min(count - 1, Math.max(0, Math.floor((pixels / length) * count)));
    blocks.at = along(event.clientY - box.top, box.height, blocks.down) * blocks.across + along(event.clientX - box.left, box.width, blocks.across);
    showBlocks();
  });
}

// ---------- Three packers, two suitcases ----------

const formats = { png: "image/png", jpg: "image/jpeg", webp: "image/webp" };
// Which corner to look at closely: the far shore with the sun, and letters on the sign.
const contest = [
  { key: "photo", picture: photo(), corner: [330, 130] },
  { key: "drawing", picture: drawing(), corner: [196, 42] },
];
const look = { format: "jpg", files: {} };
let round = 0;

async function pack() {
  const mine = ++round;
  put("contest-quality-name", value("contest-quality"));
  for (const { key, picture } of contest) {
    const files = {};
    for (const [format, type] of Object.entries(formats)) {
      files[format] = format === "png" && look.files[key] ? look.files[key].png : await blobOf(picture, type, Number(value("contest-quality")) / 100);
      if (mine !== round) return;
    }
    look.files[key] = files;
    const able = (format) => files[format].type === formats[format];
    const most = Math.max(...Object.values(files).map(({ size }) => size));
    const least = Math.min(...Object.keys(formats).filter(able).map((format) => files[format].size));
    for (const [format, { size }] of Object.entries(files)) {
      const row = $(`#contest-${key} [data-bar="${format}"]`);
      $("b", row).textContent = able(format) ? `${bytesInWords(size)}${size === least ? ", de kleinste" : ""}` : "kan deze browser niet maken";
      $("i", row).style.width = able(format) ? `${(size / most) * 100}%` : "0";
    }
  }
  await lookClosely();
}

async function lookClosely() {
  for (const button of $$("[data-look]")) button.setAttribute("aria-pressed", button.dataset.look === look.format);
  for (const { key, corner } of contest) {
    const canvas = $(`#contest-${key} canvas`);
    const picture = await createImageBitmap(look.files[key][look.format]);
    canvas.getContext("2d").drawImage(picture, ...corner, canvas.width, canvas.height, 0, 0, canvas.width, canvas.height);
    picture.close();
  }
}

let pause;
$("#contest-quality").addEventListener("input", () => {
  clearTimeout(pause);
  pause = setTimeout(pack, 80);
});
for (const button of $$("[data-look]")) {
  button.addEventListener("click", () => {
    look.format = button.dataset.look;
    lookClosely();
  });
}
pack();

// ---------- Fewer pixels ----------

function shrink() {
  const width = Number(value("photo-width"));
  const height = width * 0.75;
  const left = 4000 / width;
  put("photo-size", `${dutch(width)} × ${dutch(height)}`);
  $("#photo-now").style.width = `${(width / 4000) * 100}%`;
  const millions = (width * height) / 1e6;
  put(
    "photo-text",
    left === 1
      ? "Alle 12 miljoen pixels gaan mee."
      : `Dat zijn ${millions < 1 ? dutch(width * height) : `${dutch(millions, { maximumFractionDigits: 1 })} miljoen`} pixels in plaats van 12 miljoen. Van elke ${dutch(left ** 2, { maximumFractionDigits: 1 })} pixels blijft er 1 over.`,
  );
}
$("#photo-width").addEventListener("input", shrink);

// What only moves with a script, shows only with one.
$$("[data-live]").forEach((part) => (part.hidden = false));
