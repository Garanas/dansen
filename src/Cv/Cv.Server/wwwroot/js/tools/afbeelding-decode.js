// Pictures from files, for the tools "afbeelding" and "ico": read them, make them smaller, hand them over as bytes.
import { $, dutch } from "../tool.js";

/** What is wrong, in words for the page. */
export class Problem extends Error {}

const largestFile = 100_000_000;
// An SVG that names no size of its own has no pixels either: its longest side becomes this.
const sizeless = 1024;

/** "1,2 MB". Counted in thousands, as a file manager on a Mac and most websites do. */
export function bytesInWords(bytes) {
  if (bytes < 1000) return `${bytes} ${bytes === 1 ? "byte" : "bytes"}`;
  const [size, unit] = bytes < 999_950 ? [bytes / 1000, "kB"] : [bytes / 1e6, "MB"];
  return `${dutch(size, { maximumFractionDigits: 1 })} ${unit}`;
}

export const isSvg = (file) => file.type === "image/svg+xml" || /\.svg$/i.test(file.name);

/** Only the first bytes tell what a file is; its name may lie. */
async function isHeic(file) {
  const start = new TextDecoder("latin1").decode(await file.slice(4, 12).arrayBuffer());
  return /^ftyp(hei|hev|mif1|msf1)/.test(start) || /\.hei[cf]$/i.test(file.name);
}

/**
 * Reads a picture. Its turn (EXIF) is applied already, so width and height are what you see.
 * Call close() when done: 48 megapixels take almost 200 MB of memory. "shown" is a file an <img> can show.
 * @returns {{ source: CanvasImageSource, shown: Blob, width: number, height: number, vector: boolean, close: () => void }}
 */
export async function readPicture(file) {
  if (!file.size) throw new Problem("Dit bestand is leeg.");
  if (file.size > largestFile) throw new Problem(`Dit bestand is ${bytesInWords(file.size)}. Het mag hoogstens ${bytesInWords(largestFile)} zijn.`);
  if (isSvg(file)) return readSvg(await file.text());
  try {
    // Decodes beside the page, so a large photo does not freeze it.
    const source = await createImageBitmap(file, { imageOrientation: "from-image" });
    return { source, width: source.width, height: source.height, shown: file, vector: false, close: () => source.close() };
  } catch {
    // An older browser may know the format in an <img> only.
  }
  try {
    const source = await loadImage(file);
    if (source.naturalWidth) {
      return { source, width: source.naturalWidth, height: source.naturalHeight, shown: file, vector: false, close: () => source.removeAttribute("src") };
    }
  } catch {
    // Neither way.
  }
  throw new Problem(
    (await isHeic(file))
      ? "Dit is een HEIC-foto, en die kan deze browser niet lezen. Een recente Safari kan het wel. Of bewaar de foto eerst als JPG."
      : "Dit bestand kan je browser niet als afbeelding lezen. Misschien is het beschadigd, of is het iets anders.",
  );
}

async function loadImage(blob) {
  const image = new Image();
  const address = URL.createObjectURL(blob);
  image.src = address;
  try {
    await image.decode();
  } finally {
    URL.revokeObjectURL(address);
  }
  return image;
}

const pixelsPer = { "": 1, px: 1, pt: 4 / 3, pc: 16, in: 96, cm: 96 / 2.54, mm: 96 / 25.4 };
/** A length of an SVG in pixels; 0 for none, and for one that depends on its surroundings (100%, 2em). */
function lengthOf(text) {
  const [, number, unit] = /^\s*(\d*\.?\d+)\s*([a-z]*)\s*$/i.exec(text ?? "") ?? [];
  return Number(number ?? 0) * (pixelsPer[unit?.toLowerCase()] ?? 0);
}

/** Firefox draws no SVG without a width and height, and other browsers guess 300 by 150. So they are written in. */
async function readSvg(text) {
  // Copied out of a web page it often misses this line, and without it no browser sees a picture.
  if (!/xmlns\s*=/.test(text)) text = text.replace(/<svg\b/i, '<svg xmlns="http://www.w3.org/2000/svg"');
  const root = new DOMParser().parseFromString(text, "image/svg+xml").documentElement;
  if (root.localName !== "svg" || $("parsererror", root)) throw new Problem("In deze SVG zit een fout, waardoor hij niet te tekenen is.");

  const [, , boxWidth, boxHeight] = (root.getAttribute("viewBox") ?? "").trim().split(/[\s,]+/).map(Number);
  const ratio = boxWidth > 0 && boxHeight > 0 ? boxWidth / boxHeight : 0;
  let [width, height] = [lengthOf(root.getAttribute("width")), lengthOf(root.getAttribute("height"))];
  if (!width && !height && ratio) [width, height] = ratio > 1 ? [sizeless, sizeless / ratio] : [sizeless * ratio, sizeless];
  width ||= ratio ? height * ratio : 300;
  height ||= ratio ? width / ratio : 150;
  // Without a viewBox the drawing would not grow or shrink along.
  if (!ratio) root.setAttribute("viewBox", `0 0 ${width} ${height}`);
  root.setAttribute("width", width);
  root.setAttribute("height", height);

  const blob = new Blob([new XMLSerializer().serializeToString(root)], { type: "image/svg+xml" });
  try {
    const source = await loadImage(blob);
    const [wide, high] = [width, height].map((side) => Math.max(1, Math.round(side)));
    return { source, shown: blob, width: wide, height: high, vector: true, close() {} };
  } catch {
    throw new Problem("Deze SVG kan je browser niet tekenen.");
  }
}

/** An empty canvas. A browser that can't make one this large says nothing and draws nothing, so that is tried first. */
export function canvasOf(width, height) {
  const canvas = document.createElement("canvas");
  canvas.width = width;
  canvas.height = height;
  const paint = canvas.getContext("2d");
  if (width * height > 4_000_000 && paint) {
    paint.fillRect(width - 1, height - 1, 1, 1);
    let drawn = 0;
    try {
      drawn = paint.getImageData(width - 1, height - 1, 1, 1).data[3];
    } catch {
      // Too large for this browser as well.
    }
    paint.clearRect(0, 0, width, height);
    if (!drawn) {
      throw new Problem(`Een plaatje van ${dutch(width)} × ${dutch(height)} pixels is te groot voor deze browser. Vul een kleinere breedte of hoogte in.`);
    }
  }
  return canvas;
}

/** The picture on a canvas of this size. In one large step a browser skips pixels, so it goes in halves: then every
 *  pixel counts. An SVG is drawn at the right size at once. */
export function resized(picture, width, height) {
  let { source, width: fromWidth, height: fromHeight } = picture;
  const draw = (toWidth, toHeight) => {
    const canvas = canvasOf(toWidth, toHeight);
    const paint = canvas.getContext("2d");
    paint.imageSmoothingQuality = "high";
    if (picture.vector) paint.drawImage(source, 0, 0, toWidth, toHeight);
    else paint.drawImage(source, 0, 0, fromWidth, fromHeight, 0, 0, toWidth, toHeight);
    return canvas;
  };
  while (!picture.vector && (fromWidth >= width * 2 || fromHeight >= height * 2)) {
    const [halfWidth, halfHeight] = [Math.max(width, Math.ceil(fromWidth / 2)), Math.max(height, Math.ceil(fromHeight / 2))];
    if (halfWidth === width && halfHeight === height) break;
    source = draw(halfWidth, halfHeight);
    [fromWidth, fromHeight] = [halfWidth, halfHeight];
  }
  return draw(width, height);
}

/** A small canvas as a file, in a few milliseconds. */
function blobAtOnce(canvas, type, quality) {
  const [, made, text] = /^data:([^;,]+);base64,(.+)$/.exec(canvas.toDataURL(type, quality)) ?? [];
  return made ? new Blob([Uint8Array.from(atob(text), (c) => c.charCodeAt(0))], { type: made }) : null;
}

/**
 * The canvas as a file. Check its type: a browser that can't write the one asked for makes a PNG and says nothing.
 * toBlob keeps the page free while a large picture is made. But Chrome lets it wait for a quiet moment, up to a second
 * after a click, so ten small icons would take ten seconds.
 */
export async function blobOf(canvas, type = "image/png", quality) {
  const isSmall = canvas.width * canvas.height <= 1_000_000;
  let blob;
  try {
    blob = isSmall ? blobAtOnce(canvas, type, quality) : await new Promise((done) => canvas.toBlob(done, type, quality));
  } catch {
    throw new Problem("Deze afbeelding haalt iets op van een andere plek, en dan mag de browser hem niet bewaren.");
  }
  if (!blob) throw new Problem("Je browser kreeg dit plaatje niet gemaakt. Probeer een kleinere maat of een andere soort.");
  return blob;
}

export const bytesOf = async (blob) => new Uint8Array(await blob.arrayBuffer());

/** Lets files be dropped on the form, or pasted on the page, as if they were picked in the field. */
export function takeDrops(form, input) {
  const take = (files) => {
    const chosen = new DataTransfer();
    for (const file of input.multiple ? files : [files[0]]) chosen.items.add(file);
    input.files = chosen.files;
    input.dispatchEvent(new Event("input", { bubbles: true }));
  };
  const holdsFiles = (event) => event.dataTransfer?.types.includes("Files");
  form.addEventListener("dragover", (event) => {
    if (!holdsFiles(event)) return;
    event.preventDefault();
    form.classList.add("dropping");
  });
  form.addEventListener("dragleave", (event) => {
    if (!form.contains(event.relatedTarget)) form.classList.remove("dropping");
  });
  form.addEventListener("drop", (event) => {
    form.classList.remove("dropping");
    if (!holdsFiles(event)) return;
    event.preventDefault();
    if (event.dataTransfer.files.length) take([...event.dataTransfer.files]);
  });
  document.addEventListener("paste", (event) => {
    if (event.clipboardData?.files.length) take([...event.clipboardData.files]);
  });
}
