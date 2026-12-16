// Reading a CSV as people get it from Excel: any of the usual separators, quotes, and text in UTF-8 or Windows-1252.

/** The text of a file. An older Excel saves a CSV in Windows-1252, and that is seldom valid UTF-8. */
export async function textOf(file) {
  const bytes = new Uint8Array(await file.arrayBuffer());
  // Excel's "Unicode-tekst".
  if (bytes[0] === 0xff && bytes[1] === 0xfe) return new TextDecoder("utf-16le").decode(bytes);
  try {
    return new TextDecoder("utf-8", { fatal: true }).decode(bytes);
  } catch {
    return new TextDecoder("windows-1252").decode(bytes);
  }
}

/** The separator seen most in the first row, outside quotes. */
function separatorOf(text) {
  const first = text.replace(/"[^"]*"/g, "").split(/\r?\n/, 1)[0];
  const count = (separator) => first.split(separator).length;
  return [";", ",", "\t"].reduce((best, separator) => (count(separator) > count(best) ? separator : best));
}

/** Every row as a list of cells. Empty rows stay in, so row numbers are those of the spreadsheet. */
export function readCsv(text) {
  const separator = separatorOf(text);
  const rows = [];
  let [row, cell, quoted] = [[], "", false];
  const endCell = () => {
    row.push(cell);
    cell = "";
  };
  const endRow = () => {
    endCell();
    rows.push(row);
    row = [];
  };
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (quoted) {
      if (c !== '"') cell += c;
      else if (text[i + 1] === '"') cell += text[++i];
      else quoted = false;
    } else if (c === '"' && cell === "") quoted = true;
    else if (c === separator) endCell();
    else if (c === "\n" || c === "\r") {
      if (c === "\r" && text[i + 1] === "\n") i++;
      endRow();
    } else cell += c;
  }
  if (cell || row.length) endRow();
  return rows;
}
