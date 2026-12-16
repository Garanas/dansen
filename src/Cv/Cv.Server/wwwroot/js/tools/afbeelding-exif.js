// What a camera writes into a JPG besides the picture: the EXIF block, a small TIFF file of numbered notes.

/** @returns {{ place: boolean, time: string, camera: string }} what the file tells; empty when it tells nothing */
export function readExif(bytes) {
  const told = { place: false, time: "", camera: "" };
  try {
    const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
    const start = findExif(view);
    if (start) readNotes(view, start, told);
  } catch (error) {
    // A block that is cut off or points outside the file; what was found still counts.
    if (!(error instanceof RangeError)) throw error;
  }
  return told;
}

/** A JPG is a row of segments: a mark, a length, the contents. */
function findExif(view) {
  if (view.getUint16(0) !== 0xffd8) return 0;
  for (let at = 2; at + 10 < view.byteLength && view.getUint8(at) === 0xff; at += 2 + view.getUint16(at + 2)) {
    const isExif = view.getUint16(at) === 0xffe1 && view.getUint32(at + 4) === 0x45786966;
    if (isExif) return at + 10;
    if (view.getUint16(at) === 0xffda) return 0; // from here on it is the picture itself
  }
  return 0;
}

const tags = { camera: 0x0110, more: 0x8769, gps: 0x8825, taken: 0x9003, latitude: 0x0002 };

function readNotes(view, start, told) {
  const little = view.getUint16(start) === 0x4949;
  const list = (offset) => {
    const notes = new Map();
    if (!offset) return notes;
    const count = view.getUint16(start + offset, little);
    for (let i = 0; i < count; i++) {
      const at = start + offset + 2 + i * 12;
      notes.set(view.getUint16(at, little), { length: view.getUint32(at + 4, little), at: at + 8 });
    }
    return notes;
  };
  const pointer = (note) => (note ? view.getUint32(note.at, little) : 0);
  const text = (note) => {
    if (!note) return "";
    const from = note.length > 4 ? start + pointer(note) : note.at;
    const letters = Array.from({ length: Math.min(note.length, 64) }, (_, i) => view.getUint8(from + i));
    return String.fromCharCode(...letters).split("\0")[0].trim();
  };

  const main = list(pointer({ at: start + 4 }));
  told.camera = text(main.get(tags.camera));
  told.place = list(pointer(main.get(tags.gps))).has(tags.latitude);
  told.time = text(list(pointer(main.get(tags.more))).get(tags.taken));
}
