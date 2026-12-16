// CSV to the tree of json-parser.js and back.
import { readCsv } from "../csv.js";
import { print } from "./json-parser.js";
import { Mistake } from "./gegevens-notes.js";

const ending = "\u0000einde";
const mostCells = 3_000_000;

const textNode = (text) => ({ type: "text", raw: JSON.stringify(text) });
const nothing = { type: "null", raw: "null" };

// ---------- Reading ----------

/** Every row with something in it, and its number in a spreadsheet. */
function rowsOf(text) {
  // Excel's own first line, "sep=;", says nothing about the data.
  const hint = /^sep=.\r?\n/i.exec(text)?.[0] ?? "";
  const body = text.slice(hint.length);
  // The last row must come back as a row of its own. Otherwise a quote was still open and swallowed it.
  const rows = readCsv(`${body}\n${ending}`);
  const last = rows.pop();
  if (last.length !== 1 || last[0] !== ending) {
    const lines = `${body}\n`.split("\n").length - last.at(-1).split("\n").length;
    let at = hint.length;
    for (let i = 0; i < lines; i++) at = text.indexOf("\n", at) + 1;
    throw new Mistake('Hier begint een " die nergens meer dichtgaat. Alles erna telt nu als één cel. Een " in een tekst schrijf je dubbel: "".', at);
  }
  return rows
    .map((cells, i) => ({ cells, number: i + (hint ? 2 : 1) }))
    .filter(({ cells }) => cells.some((cell) => cell.trim() !== ""));
}

/** Names for columns: every one filled in and different. */
function uniqueNames(names, notes) {
  const taken = new Set(names);
  const used = new Set();
  return names.map((name, i) => {
    let unique = name || `kolom ${i + 1}`;
    if (!name) notes.add((some) => `Een kolom zonder naam heet nu ${some}.`, `“${unique}”`, "no name");
    for (let n = 2; used.has(unique) || (unique !== name && taken.has(unique)); n++) unique = `${name || `kolom ${i + 1}`} (${n})`;
    if (name && unique !== name)
      notes.add((some) => `Een naam die al bestond kreeg een nummer: ${some}.`, `“${unique}”`, "double name");
    used.add(unique);
    return unique;
  });
}

const whole = /^-?(0|[1-9]\d*)$/;
const decimal = /^-?(0|[1-9]\d*)\.\d+$/;
const decimalComma = /^-?(0|[1-9]\d*),\d+$/;
const digits = (cell) => cell.replace(/\D/g, "").replace(/^0+/, "").length;
const truth = new Map([["true", "true"], ["waar", "true"], ["false", "false"], ["onwaar", "false"]]);

/**
 * What to make of the cells of one column. The whole column decides: one "007" between the numbers, and all of them
 * stay text. So a phone number or an article code never loses a zero, and a column never holds two kinds.
 */
function kindOf(cells, name, notes) {
  const filled = cells.filter((cell) => cell !== "");
  if (filled.length === 0) return textNode;
  if (filled.every((cell) => truth.has(cell.toLowerCase())))
    return (cell) => ({ type: "boolean", raw: truth.get(cell.toLowerCase()) });

  const withComma = filled.some((cell) => decimalComma.test(cell));
  const shape = withComma ? decimalComma : decimal;
  const odd = filled.find((cell) => !whole.test(cell) && !shape.test(cell));
  if (odd !== undefined) {
    const zero = filled.find((cell) => /^0\d+$/.test(cell));
    if (zero && filled.every((cell) => /^[\d.,-]+$/.test(cell)))
      notes.add((some) => `${some} blijft tekst. Als getal zou een nul vooraan verdwijnen.`, `“${name}” (${zero})`, `zero ${name}`);
    return textNode;
  }
  const long = filled.find((cell) => (whole.test(cell) ? !Number.isSafeInteger(Number(cell)) : digits(cell) > 15));
  if (long) {
    notes.add((some) => `${some} blijft tekst. Als getal rondt een programma het af.`, `“${name}” (${long})`, `long ${name}`);
    return textNode;
  }
  // 1,234 is a thousand and something in English, and one and something in Dutch.
  if (withComma && filled.filter((cell) => decimalComma.test(cell)).every((cell) => /,\d{3}$/.test(cell))) {
    notes.add(
      (some) => `${some} blijft tekst, want ik kan niet zien of de komma bij duizendtallen of bij decimalen hoort.`,
      `“${name}” (${filled.find((cell) => decimalComma.test(cell))})`,
      `comma ${name}`,
    );
    return textNode;
  }
  return (cell) => ({ type: "number", raw: cell.replace(",", ".") });
}

export function readTable(text, { header, types }, notes) {
  const rows = rowsOf(text);
  const names = header ? (rows.shift()?.cells ?? []).map((name) => name.trim()) : [];
  const width = rows.reduce((most, { cells }) => Math.max(most, cells.length), names.length);
  if (rows.length * width > mostCells) throw new Mistake("Deze tabel is te groot voor je browser. Knip hem in stukken.");
  if (header) {
    const longer = rows.filter(({ cells }) => cells.length > names.length);
    if (longer.length)
      notes.add(`Rij ${longer[0].number} heeft meer cellen dan er kolomnamen zijn. Klopt het scheidingsteken daar, of mist er een aanhalingsteken?`);
    const shorter = rows.filter(({ cells }) => cells.length < names.length);
    if (shorter.length) notes.add(`Rij ${shorter[0].number} heeft minder cellen dan de rest. De cellen die ontbreken zijn leeg.`);
    if (rows.length === 0 && names.length) notes.add("Er staan alleen kolomnamen in, nog geen gegevens.");
    while (names.length < width) names.push("");
  }
  const labels = header ? uniqueNames(names, notes) : [];
  const columns = Array.from({ length: width }, (_, i) =>
    types
      ? kindOf(rows.map(({ cells }) => (cells[i] ?? "").trim()), labels[i] ?? `kolom ${i + 1}`, notes)
      : null,
  );
  const cellOf = (cells, i) => {
    const cell = cells[i] ?? "";
    if (!types) return textNode(cell);
    if (cell.trim() === "") return nothing;
    return columns[i] === textNode ? textNode(cell) : columns[i](cell.trim());
  };
  const rawNames = labels.map((label) => JSON.stringify(label));
  return {
    size: { rows: rows.length, columns: width },
    tree: {
      type: "list",
      items: rows.map(({ cells }) => ({
        name: null,
        value: header
          ? { type: "object", items: rawNames.map((name, i) => ({ name, value: cellOf(cells, i) })) }
          : { type: "list", items: cells.map((_, i) => ({ name: null, value: cellOf(cells, i) })) },
      })),
    },
  };
}

// ---------- Writing ----------

/** The list that becomes the rows. One object is one row, unless it is only a wrapper around a list. */
function rowsIn(tree, notes) {
  if (tree.type === "list") return tree.items.map(({ value }) => value);
  if (tree.type === "object" && tree.items.length === 1) {
    const [{ name, value }] = tree.items;
    if (value.type === "list" && value.items.length && value.items.every((item) => item.value.type === "object")) {
      notes.add(`De rijen komen uit de lijst “${JSON.parse(name)}”. Die naam zelf past niet in de tabel.`);
      return value.items.map((item) => item.value);
    }
  }
  if (tree.type === "object") notes.add("Dit is geen lijst maar één ding, dus het wordt een tabel met één rij.");
  else notes.add("Dit is één losse waarde, dus het wordt een tabel met één cel.");
  return [tree];
}

/** Boxes in a row become columns with a dot: adres.stad. */
function flatten(value, put, notes, path = []) {
  for (const item of value.items) {
    const steps = [...path, JSON.parse(item.name)];
    if (item.value.type === "object" && item.value.items.length) {
      flatten(item.value, put, notes, steps);
      continue;
    }
    if (steps.length > 1) notes.add((some) => `Wat dieper zat, kreeg een kolom met een punt in de naam: ${some}.`, steps.join("."), "nested");
    put(steps, item.value);
  }
}

// What Excel takes for a formula. A phone number such as +31 6 and a plain -5 do no harm.
const isFormula = (text) => /^[=@\t\r]/.test(text) || (/^[+-]/.test(text) && !/^[+-][\d\s().,-]*$/.test(text));

export function writeTable(tree, { separator, harmless }, notes) {
  const excel = separator === ";";
  const rows = rowsIn(tree, notes);
  const lists = rows.length > 0 && rows.every(({ type }) => type === "list");
  const columns = new Map();
  const lines = rows.map((row) => {
    const line = new Map();
    const put = (steps, value) => {
      const key = JSON.stringify(steps);
      if (!columns.has(key)) columns.set(key, { name: steps.join("."), index: columns.size });
      line.set(columns.get(key).index, value);
    };
    if (lists) row.items.forEach(({ value }, i) => put([i], value));
    else if (row.type === "object") flatten(row, put, notes);
    else put(["waarde"], row);
    return line;
  });
  if (lines.length * columns.size > mostCells)
    throw new Mistake("Elke rij heeft weer andere namen. De tabel wordt daardoor te groot: meer dan 3 miljoen cellen.");
  if (rows.length === 0) notes.add("De lijst is leeg, dus er is niets om in een tabel te zetten.");

  let gaps = 0;
  const quote = (text) =>
    text.includes(separator) || /["\r\n]|^\s|\s$/.test(text) ? `"${text.replaceAll('"', '""')}"` : text;
  const safe = (text) => {
    if (!isFormula(text)) return quote(text);
    if (harmless) return quote(`'${text}`);
    notes.add((some) => `Excel ziet dit als een formule: ${some}. Komt het van een ander, vink dan ‘Formules onschadelijk maken’ aan.`, text, "formula");
    return quote(text);
  };
  const cell = (value) => {
    if (value === undefined) {
      gaps++;
      return "";
    }
    if (value.items) {
      if (value.items.length) notes.add("Een lijst past niet in één cel. Hij staat er als JSON.");
      return quote(print(value));
    }
    if (value.type === "null") return "";
    if (value.type === "number") {
      if (excel && digits(value.raw) > 15) warnExcel(value.raw);
      return quote(excel ? value.raw.replace(".", ",") : value.raw);
    }
    const text = value.type === "text" ? JSON.parse(value.raw) : value.raw;
    if (excel && (/^0\d+$/.test(text) || /^\d{16,}$/.test(text))) warnExcel(text);
    return safe(text);
  };
  const warnExcel = (text) =>
    notes.add(
      (some) => `Het bestand klopt, maar open je het met een dubbelklik, dan kan Excel ${some} veranderen. Haal het op via Gegevens, ‘Van tekst/CSV’, en maak van die kolom tekst.`,
      text,
      "excel",
    );

  const table = lines.map((line) => Array.from({ length: columns.size }, (_, i) => cell(line.get(i))).join(separator));
  if (!lists && columns.size) table.unshift(uniqueNames([...columns.values()].map(({ name }) => name), notes).map(safe).join(separator));
  if (gaps && !lists) notes.add("Niet elke rij heeft dezelfde namen. Wat ergens ontbreekt, is een lege cel.");
  return {
    size: { rows: rows.length, columns: columns.size },
    text: table.join("\n"),
    // Windows line ends are what the description of CSV (RFC 4180) asks for. The mark in front tells Excel it is UTF-8.
    file: table.length ? `${excel ? "\uFEFF" : ""}${table.join("\r\n")}\r\n` : "",
  };
}
