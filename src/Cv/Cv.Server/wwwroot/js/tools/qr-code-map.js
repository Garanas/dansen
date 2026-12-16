// Where everything is in a QR code (ISO/IEC 18004): which squares help the camera, and which eight squares hold which
// byte. The library only draws; the story needs to know what it drew.

// Per version, 1 to 40: how many spare bytes every block has, and in how many blocks the bytes are divided.
const numbers = (text) => text.split(" ").map(Number);
const spare = {
  L: numbers(
    "7 10 15 20 26 18 20 24 30 18 20 24 26 30 22 24 28 30 28 28 28 28 30 30 26 28 30 30 30 30 30 30 30 30 30 30 30 30 30 30",
  ),
  M: numbers(
    "10 16 26 18 24 16 18 22 22 26 30 22 22 24 24 28 28 26 26 26 26 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28 28",
  ),
  Q: numbers(
    "13 22 18 26 18 24 18 22 20 24 28 26 24 20 30 24 28 28 26 30 28 30 30 30 30 28 30 30 30 30 30 30 30 30 30 30 30 30 30 30",
  ),
  H: numbers(
    "17 28 22 16 22 28 26 26 24 28 24 28 22 24 24 30 28 28 26 28 30 24 30 30 30 30 30 30 30 30 30 30 30 30 30 30 30 30 30 30",
  ),
};
const blocks = {
  L: numbers("1 1 1 1 1 2 2 2 2 4 4 4 4 4 6 6 6 6 7 8 8 9 9 10 12 12 12 13 14 15 16 17 18 19 19 20 21 22 24 25"),
  M: numbers("1 1 1 2 2 4 4 4 5 5 5 8 9 9 10 10 11 13 14 16 17 17 18 20 21 23 25 26 28 29 31 33 35 37 38 40 43 45 47 49"),
  Q: numbers("1 1 2 2 4 4 6 6 8 8 8 10 12 16 12 17 16 18 21 20 23 23 25 27 29 34 34 35 38 40 43 45 48 51 53 56 59 62 65 68"),
  H: numbers("1 1 2 4 4 4 5 6 8 8 11 11 16 16 18 16 19 21 25 25 25 34 30 32 35 37 40 42 45 48 51 54 57 60 63 66 70 74 77 81"),
};
// The smallest codes keep some spare bytes back, to notice damage that is too large instead of reading nonsense.
const keptBack = { "1L": 3, "1M": 2, "1Q": 1, "1H": 1, "2L": 2, "3L": 1 };

const sizeOf = (version) => version * 4 + 17;

/** The centres of the small squares, along one side. */
function alignmentLines(version) {
  if (version === 1) return [];
  const count = Math.floor(version / 7) + 2;
  const step = version === 32 ? 26 : Math.ceil((version * 4 + 4) / (count * 2 - 2)) * 2;
  return [6, ...Array.from({ length: count - 1 }, (_, i) => sizeOf(version) - 7 - (count - 2 - i) * step)];
}

/** What the square at x, y is for: "find", "align", "time", "format" or "data". */
function partFinder(version) {
  const size = sizeOf(version);
  const lines = alignmentLines(version);
  const near = (v) => lines.find((line) => Math.abs(line - v) <= 2);
  const inCorner = (x, y) => (x < 8 && y < 8) || (x >= size - 8 && y < 8) || (x < 8 && y >= size - 8);
  const isVersion = (a, b) => version >= 7 && a < 6 && b >= size - 11;
  return (x, y) => {
    if (inCorner(x, y)) return "find";
    const [column, row] = [near(x), near(y)];
    if (column !== undefined && row !== undefined && !inCorner(column, row)) return "align";
    if (x === 6 || y === 6) return "time";
    if ((y === 8 && (x < 9 || x >= size - 8)) || (x === 8 && (y < 9 || y >= size - 8))) return "format";
    return isVersion(x, y) || isVersion(y, x) ? "format" : "data";
  };
}

/** The squares that hold data in reading order: two columns at a time from the right, up and down in turn. */
function readingOrder(size, partOf) {
  const cells = [];
  let up = true;
  for (let right = size - 1; right > 0; right -= 2) {
    if (right === 6) right = 5; // the dotted line takes a whole column
    for (let i = 0; i < size; i++) {
      const y = up ? size - 1 - i : i;
      for (const x of [right, right - 1]) if (partOf(x, y) === "data") cells.push([x, y]);
    }
    up = !up;
  }
  return cells;
}

/** Everything about a code of this version and level of correction. */
export function mapOf(version, level) {
  const size = sizeOf(version);
  const partOf = partFinder(version);
  const cells = readingOrder(size, partOf);
  const total = Math.floor(cells.length / 8);
  const blockCount = blocks[level][version - 1];
  const spareBytes = spare[level][version - 1];
  // The last blocks may be one byte longer than the first.
  const dataBytes = Array.from({ length: blockCount }, (_, b) => Math.floor((total + b) / blockCount) - spareBytes);

  // The bytes of the blocks are dealt like cards, so a stain never hits a single block.
  const dealt = [];
  for (let place = 0; place < Math.max(...dataBytes); place++) {
    dataBytes.forEach((length, block) => place < length && dealt.push({ block, place }));
  }
  for (let i = 0; i < spareBytes; i++) dataBytes.forEach((length, block) => dealt.push({ block, place: length + i }));

  const starts = dataBytes.map((_, b) => dataBytes.slice(0, b).reduce((sum, length) => sum + length, 0));
  const dealtAt = new Map(dealt.map(({ block, place }, i) => [`${block}/${place}`, i]));
  /** The square of a bit of the message, counted from its start. */
  const cellOfBit = (bit) => {
    const byte = Math.floor(bit / 8);
    const block = starts.findLastIndex((start) => start <= byte);
    return cells[dealtAt.get(`${block}/${byte - starts[block]}`) * 8 + (bit % 8)];
  };
  const repairs = Math.floor((spareBytes - (keptBack[`${version}${level}`] ?? 0)) / 2);
  return { version, size, partOf, cells, dealt, blockCount, repairs, cellOfBit };
}

/** In front of the text: 4 bits for the kind, then 8 or 16 for the length. */
export const headerBits = (version) => (version < 10 ? 12 : 20);

const squares = Array.from({ length: 40 }, (_, i) => readingOrder(sizeOf(i + 1), partFinder(i + 1)).length);
const room = (version, level) =>
  Math.floor(
    (8 * (Math.floor(squares[version - 1] / 8) - spare[level][version - 1] * blocks[level][version - 1]) - headerBits(version)) /
      8,
  );

/** The most bytes of text a code can hold. */
export const mostBytes = (level) => room(40, level);

/** The smallest version that holds this many bytes, or undefined when none does. */
export const versionFor = (bytes, level) => squares.findIndex((_, i) => room(i + 1, level) >= bytes) + 1 || undefined;

/** What a round stain covers; its x, y and radius are fractions of the width of the code. Every byte it touches counts
 *  as lost, even when the colour happens to be right: the camera can't tell. */
export function damageOf(map, stain) {
  const reach = stain.radius * map.size;
  const beside = (centre, at) => Math.max(at - centre, centre - at - 1, 0); // from the centre to the nearest edge
  const touched = (x, y) => Math.hypot(beside(stain.x * map.size, x), beside(stain.y * map.size, y)) < reach;

  const lost = Array(map.blockCount).fill(0);
  map.dealt.forEach(({ block }, i) => {
    if (map.cells.slice(i * 8, i * 8 + 8).some(([x, y]) => touched(x, y))) lost[block]++;
  });

  let corner = false;
  const label = { near: 0, far: 0 }; // it is printed twice: around the first corner, and along the two others
  for (let y = 0; y < map.size; y++) {
    for (let x = 0; x < map.size; x++) {
      if (!touched(x, y)) continue;
      const part = map.partOf(x, y);
      if (part === "find") corner = true;
      if (part === "format" && (x === 8 || y === 8)) label[x < 9 && y < 9 ? "near" : "far"]++;
    }
  }
  const worst = Math.max(...lost);
  return {
    bytes: lost.reduce((sum, count) => sum + count, 0),
    worst,
    corner,
    // Either copy of the label survives three wrong squares.
    readable: worst <= map.repairs && !corner && Math.min(label.near, label.far) <= 3,
  };
}
