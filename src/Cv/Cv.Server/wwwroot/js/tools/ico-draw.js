// The drawings for an icon: a picture fitted in a square, or letters on a shape.
import { canvasOf, resized } from "./afbeelding-decode.js";

// More is never needed: the largest icon is 512 pixels.
const enough = 1024;

/** A large photo once made smaller, so the ten icons after it are quick. */
export function shrunk(picture) {
  const scale = enough / Math.min(picture.width, picture.height);
  if (picture.vector || scale >= 1) return picture;
  const [width, height] = [picture.width, picture.height].map((side) => Math.round(side * scale));
  const source = resized(picture, width, height);
  picture.close();
  return { source, width, height, vector: false, close() {} };
}

/** @param crop cut off what sticks out of the square, instead of leaving room beside it */
export function drawPicture(picture, size, crop, part = 1) {
  const sides = [picture.width, picture.height];
  const scale = (size * part) / (crop ? Math.min(...sides) : Math.max(...sides));
  const [width, height] = sides.map((side) => Math.max(1, Math.round(side * scale)));
  const canvas = canvasOf(size, size);
  canvas.getContext("2d").drawImage(resized(picture, width, height), Math.round((size - width) / 2), Math.round((size - height) / 2));
  return canvas;
}

const family = '"Bricolage Grotesque", system-ui, "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", sans-serif';
export const isEmoji = (text) => /\p{Extended_Pictographic}|\p{Regional_Indicator}|⃣/u.test(text);

/** The font of the site has to be there before a canvas can use it. */
export const fontReady = () => document.fonts.load(`700 100px ${family}`).catch(() => {});

/** @param look { text, shape: "rounded" | "round" | "square" | "none", background, colour } */
export function drawLetters({ text, shape, background, colour }, size) {
  const canvas = canvasOf(size, size);
  const paint = canvas.getContext("2d");
  paint.fillStyle = background;
  paint.beginPath();
  if (shape === "round") paint.arc(size / 2, size / 2, size / 2, 0, 2 * Math.PI);
  else if (shape === "rounded" && paint.roundRect) paint.roundRect(0, 0, size, size, size * 0.22);
  else if (shape !== "none") paint.rect(0, 0, size, size);
  paint.fill();

  // Measured large, because small letters are rounded to whole pixels.
  paint.font = `700 100px ${family}`;
  const box = paint.measureText(text);
  const [wide, high] = [box.actualBoundingBoxLeft + box.actualBoundingBoxRight, box.actualBoundingBoxAscent + box.actualBoundingBoxDescent];
  const room = size * (shape === "none" ? 0.98 : isEmoji(text) ? 0.74 : shape === "round" ? 0.62 : 0.7);
  const scale = Math.min(room / wide, room / high, size / 100) || 0;
  paint.font = `700 ${100 * scale}px ${family}`;
  paint.fillStyle = colour;
  paint.fillText(
    text,
    (size - wide * scale) / 2 + box.actualBoundingBoxLeft * scale,
    (size - high * scale) / 2 + box.actualBoundingBoxAscent * scale,
  );
  return canvas;
}

/** The same on a colour from edge to edge, for a telephone that can't show through it. */
export function onColour(canvas, colour) {
  const paint = canvas.getContext("2d");
  paint.globalCompositeOperation = "destination-over";
  paint.fillStyle = colour;
  paint.fillRect(0, 0, canvas.width, canvas.height);
  return canvas;
}

export function showsThrough(canvas) {
  const { data } = canvas.getContext("2d").getImageData(0, 0, canvas.width, canvas.height);
  for (let i = 3; i < data.length; i += 4) if (data[i] < 250) return true;
  return false;
}
