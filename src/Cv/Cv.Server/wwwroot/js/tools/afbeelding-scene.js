// Two pictures to try things on, made here: a "photo" (soft shades and grain) and a drawing (flat colours, sharp edges).

/** Random, but the same every time: a number from 0 to 1 for a point on a grid. */
function dice(x, y) {
  let n = Math.imul(x, 374761393) + Math.imul(y, 668265263);
  n = Math.imul(n ^ (n >>> 13), 1274126177);
  return ((n ^ (n >>> 16)) >>> 0) / 2 ** 32;
}

/** Those numbers with soft slopes between them, in three sizes on top of each other: clouds, hills, waves. */
function mist(x, y) {
  let [sum, weight] = [0, 0.57];
  for (let layer = 0; layer < 3; layer++) {
    const [left, top] = [Math.floor(x), Math.floor(y)];
    const [a, b] = [x - left, y - top].map((t) => t * t * (3 - 2 * t));
    const upper = dice(left, top) * (1 - a) + dice(left + 1, top) * a;
    const lower = dice(left, top + 1) * (1 - a) + dice(left + 1, top + 1) * a;
    sum += weight * (upper * (1 - b) + lower * b);
    [x, y, weight] = [x * 2.1 + 17, y * 2.1 + 31, weight / 2];
  }
  return sum;
}

const mix = (from, to, part) => from.map((value, i) => value + (to[i] - value) * Math.min(1, Math.max(0, part)));

/** An evening by the water. */
export function photo(width = 600, height = 400) {
  const canvas = document.createElement("canvas");
  [canvas.width, canvas.height] = [width, height];
  const paint = canvas.getContext("2d");
  const image = paint.createImageData(width, height);
  const sky = (x, y) => {
    const glow = Math.exp(-((x - 0.95) ** 2 * 5 + (y - 0.5) ** 2 * 22));
    const base = mix(mix([58, 96, 150], [246, 188, 138], y / 0.58), [255, 232, 176], glow);
    const cloud = mist(x * 3.2, y * 9) - 0.5;
    const disc = Math.hypot(x - 0.95, y - 0.44) < 0.052 ? 1 : 0;
    return mix(mix(base, [236, 168, 152], cloud * 3.4), [255, 246, 214], disc);
  };
  for (let row = 0; row < height; row++) {
    for (let column = 0; column < width; column++) {
      const [x, y] = [column / height, row / height];
      const far = 0.5 - mist(x * 2.2 + 5, 1) * 0.16;
      const near = 0.62 - mist(x * 3 + 40, 7) * 0.2 - Math.max(0, 0.5 - x) * 0.14;
      let colour;
      if (y > 0.6) {
        const ripple = mist(x * 5, y * 60) - 0.5;
        colour = mix(sky(x + ripple * 0.1, 1.1 - y), [26, 50, 78], 0.42 + (y - 0.6) * 0.7 + ripple * 0.9);
      } else if (y > near) colour = mix([24, 46, 40], [78, 98, 62], mist(x * 34, y * 34) * 1.3 - 0.2);
      else if (y > far) colour = mix([104, 112, 140], [150, 136, 146], (y - far) * 5);
      else colour = sky(x, y);
      const grain = (dice(column + 900, row) - 0.5) * 9;
      const at = (row * width + column) * 4;
      for (let i = 0; i < 3; i++) image.data[at + i] = colour[i] + grain;
      image.data[at + 3] = 255;
    }
  }
  paint.putImageData(image, 0, 0);
  return canvas;
}

/** A train at a platform, with a sign that has to stay readable. */
export function drawing(width = 600, height = 400) {
  const canvas = document.createElement("canvas");
  [canvas.width, canvas.height] = [width, height];
  const paint = canvas.getContext("2d");
  paint.scale(width / 600, height / 400);
  const box = (colour, x, y, w, h, round = 0) => {
    paint.fillStyle = colour;
    paint.beginPath();
    if (round && paint.roundRect) paint.roundRect(x, y, w, h, round);
    else paint.rect(x, y, w, h);
    paint.fill();
  };
  box("#cfe3f3", 0, 0, 600, 400);
  box("#b9aea1", 0, 330, 600, 70);
  box("#57606b", 0, 322, 600, 8);
  box("#ffc61a", 60, 170, 480, 136, 26);
  box("#17409a", 60, 252, 480, 30);
  for (let i = 0; i < 5; i++) box("#2c333b", 84 + i * 90, 192, 68, 44, 8);
  for (const x of [130, 200, 400, 470]) {
    paint.fillStyle = "#23282e";
    paint.beginPath();
    paint.arc(x, 306, 17, 0, 7);
    paint.fill();
  }
  box("#17409a", 170, 34, 260, 84, 8);
  box("#57606b", 294, 118, 12, 52);
  paint.fillStyle = "#fff";
  paint.textAlign = "center";
  paint.font = "700 34px sans-serif";
  paint.fillText("Amersfoort", 300, 78);
  paint.font = "500 17px sans-serif";
  paint.fillText("spoor 3 · richting Utrecht", 300, 103);
  return canvas;
}
