// The .ico file: a head of 6 bytes, a label of 16 bytes for every drawing, and then the drawings, each a whole PNG.
const headLength = 6;
const labelLength = 16;

/**
 * @param drawings a list of { size, bytes }: how many pixels wide and high, and the PNG
 * @returns {{ bytes: Uint8Array, places: number[] }} the file, and at which byte each drawing starts
 */
export function icoOf(drawings) {
  const start = headLength + labelLength * drawings.length;
  const bytes = new Uint8Array(drawings.reduce((sum, drawing) => sum + drawing.bytes.length, start));
  const view = new DataView(bytes.buffer);
  view.setUint16(2, 1, true); // an icon; 2 would be a mouse pointer
  view.setUint16(4, drawings.length, true);

  const places = [];
  let place = start;
  drawings.forEach((drawing, i) => {
    const label = headLength + labelLength * i;
    // One byte holds 255 at most, so 256 is written as 0: setUint8 keeps the last eight bits.
    view.setUint8(label, drawing.size);
    view.setUint8(label + 1, drawing.size);
    view.setUint16(label + 4, 1, true); // layers of colour: always one
    view.setUint16(label + 6, 32, true); // bits per pixel: red, green, blue and transparency
    view.setUint32(label + 8, drawing.bytes.length, true);
    view.setUint32(label + 12, place, true);
    bytes.set(drawing.bytes, place);
    places.push(place);
    place += drawing.bytes.length;
  });
  return { bytes, places };
}
