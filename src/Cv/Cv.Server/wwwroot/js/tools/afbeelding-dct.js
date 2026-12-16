// The heart of JPG, for blocks of 8 by 8 pixels in grey: turn them into waves, round those off, and turn them back.

// How coarse each wave is rounded at quality 50: the example table for brightness in the JPEG standard (annex K).
const table = [
  16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55, 14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62, 18, 22, 37,
  56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92, 49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
];

/** The table for a quality of 1 to 100, worked out as the much used libjpeg does. */
export function stepsFor(quality) {
  const scale = quality < 50 ? 5000 / quality : 200 - 2 * quality;
  return table.map((step) => Math.min(255, Math.max(1, Math.floor((step * scale + 50) / 100))));
}

// wave[u][x]: how high wave u stands at pixel x.
const wave = Array.from({ length: 8 }, (_, u) =>
  Array.from({ length: 8 }, (_, x) => (u ? 0.5 : Math.SQRT1_2 / 2) * Math.cos(((2 * x + 1) * u * Math.PI) / 16)),
);

/** First along the rows, then along the columns. */
function transform(block, factor) {
  const pass = (from) => {
    const to = new Float64Array(64);
    for (let row = 0; row < 8; row++) {
      for (let i = 0; i < 8; i++) {
        let sum = 0;
        for (let j = 0; j < 8; j++) sum += from[row * 8 + j] * factor(i, j);
        to[i * 8 + row] = sum; // turned over, so the second pass does the columns
      }
    }
    return to;
  };
  return pass(pass(block));
}

/** @param pixels 64 shades, 0 to 255
 *  @returns {{ kept: number[], pixels: number[] }} the numbers JPG writes down, and the shades it makes of them */
export function squeeze(pixels, steps) {
  const waves = transform(
    pixels.map((shade) => shade - 128),
    (u, x) => wave[u][x],
  );
  const kept = Array.from(waves, (height, i) => Math.round(height / steps[i]) + 0);
  const back = transform(
    kept.map((number, i) => number * steps[i]),
    (x, u) => wave[u][x],
  );
  return { kept, pixels: Array.from(back, (shade) => Math.min(255, Math.max(0, Math.round(shade + 128)))) };
}
