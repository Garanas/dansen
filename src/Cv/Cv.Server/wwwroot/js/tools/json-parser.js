// Reads JSON ourselves instead of with JSON.parse: every browser words a mistake differently and some leave out
// where it is, and JSON.parse rounds large numbers. The tree keeps numbers and texts exactly as they were written.

const deepest = 500;
const types = { "{": "object", "[": "list", '"': "text", t: "boolean", f: "boolean", n: "null" };

/** A mistake, with the index in the text where it is and a Dutch explanation. */
export class JsonMistake extends Error {
  constructor(at, message) {
    super(message);
    this.at = at;
  }
}

/**
 * The value in the text as a tree: { type, raw } for a text, number, boolean or null, and { type, items } for an
 * object or list. An item is { name, value }; name is the raw text of the name, or null in a list.
 */
export function parse(text) {
  let at = 0;

  const fail = (message, where = at) => {
    throw new JsonMistake(where, message);
  };
  const skipSpace = () => {
    while (" \t\n\r".includes(text[at] || "x")) at++;
  };
  const take = (pattern) => {
    pattern.lastIndex = at;
    const found = pattern.exec(text);
    if (found) at += found[0].length;
    return found?.[0];
  };
  /** The place just after the last thing before here: where a forgotten comma belongs. */
  const afterPrevious = () => text.slice(0, at).trimEnd().length;

  function readText() {
    const start = at++;
    for (;;) {
      take(/[^"\\\u0000-\u001f]*/y);
      const c = text[at];
      if (c === '"') {
        at++;
        return text.slice(start, at);
      }
      if (c === undefined || c === "\n") fail('Deze tekst wordt nergens afgesloten. Zet er een " achter.', start);
      if (c !== "\\")
        fail(c === "\t" ? "Een tab in een tekst schrijf je als \\t." : "In deze tekst staat een onzichtbaar stuurteken.");
      if (!take(/\\(?:["\\/bfnrt]|u[0-9a-fA-F]{4})/y)) {
        fail('Na een \\ mag alleen " \\ / b f n r t of u met vier hextekens komen. Een gewone \\ schrijf je dubbel: \\\\.');
      }
    }
  }

  function readNumber() {
    const start = at;
    const raw = take(/-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?/y);
    if (!raw) fail("Na een min hoort een cijfer.");
    if (/\d/.test(text[at] ?? ""))
      fail("Een getal begint niet met een 0. Moet de 0 blijven staan, zet het dan tussen aanhalingstekens.", start);
    if (text[at] === ".") fail("Na de punt in een getal hoort een cijfer.");
    if (/[eE]/.test(text[at] ?? "")) fail("Na de e in een getal hoort een cijfer.");
    return { type: "number", raw };
  }

  function readList(open) {
    const close = open.char === "{" ? "}" : "]";
    const items = [];
    let comma = -1;
    at++;
    for (;;) {
      skipSpace();
      if (at >= text.length)
        fail(
          `Hier houdt het op, maar de ${open.char} van regel ${place(text, open.at).line} is nog open. Er ontbreekt een ${close}.`,
        );
      if (text[at] === close) {
        if (comma >= 0) fail(`Na deze komma komt niets meer. Haal de komma voor de ${close} weg.`, comma);
        at++;
        return { type: types[open.char], items };
      }
      if (text[at] === "}" || text[at] === "]")
        fail(
          `Hier staat een ${text[at]}, maar de ${open.char} van regel ${place(text, open.at).line} sluit je met een ${close}.`,
        );
      if (items.length > 0 && comma < 0) {
        strangeHere();
        fail("Hier ontbreekt een komma.", afterPrevious());
      }
      if (text[at] === ",") fail("Hier staat een komma te veel.");
      items.push({ name: open.char === "{" ? readName() : null, value: readValue(open.depth + 1) });
      skipSpace();
      comma = text[at] === "," ? at++ : -1;
    }
  }

  function readName() {
    if (text[at] !== '"') {
      strangeHere();
      fail("Hier hoort een naam tussen dubbele aanhalingstekens.");
    }
    const name = readText();
    skipSpace();
    if (text[at] !== ":") {
      fail(
        /[\p{L}\d]/u.test(text[at] ?? "")
          ? "Na een naam hoort een dubbele punt. Kijk ook of het aanhalingsteken hiervoor goed staat."
          : "Na een naam hoort een dubbele punt.",
      );
    }
    at++;
    return name;
  }

  /** The classic mistakes, recognised by how they start. */
  function strangeHere() {
    const c = text[at];
    if (c === "'") fail("JSON kent alleen dubbele aanhalingstekens. Maak van ' een \".");
    if (/[“”„‘’]/.test(c))
      fail('Dit is een krul-aanhalingsteken, waarschijnlijk uit een tekstverwerker. Maak er een rechte " van.');
    if (c === "#" || text.startsWith("//", at) || text.startsWith("/*", at)) fail("Commentaar mag niet in JSON. Haal het weg.");
    if (/[^\S \t\n\r]|[\u200b\u200e\u200f\u2060]/.test(c))
      fail("Hier staat een onzichtbaar teken dat eruitziet als een spatie of als niets. Haal het weg.");
  }

  function readValue(depth) {
    skipSpace();
    if (depth > deepest) fail(`Dit zit meer dan ${deepest} lagen diep. Zo ver kijkt dit gereedschap niet.`);
    const c = text[at];
    if (c === undefined) fail("Hier houdt het op, maar er moet nog een waarde komen.");
    if (c === "{" || c === "[") return readList({ char: c, at, depth });
    if (c === '"') return { type: "text", raw: readText() };
    if (c === "-" || /\d/.test(c)) return readNumber();

    const start = at;
    const word = take(/[\p{L}_$][\p{L}\d_$]*/uy);
    if (word === "true" || word === "false" || word === "null") return { type: types[c], raw: word };
    at = start;
    if (word) {
      const meant = { true: "true", false: "false", null: "null", none: "null", undefined: "null", nan: "null" }[
        word.toLowerCase()
      ];
      fail(
        meant
          ? `${word} bestaat niet in JSON. Misschien bedoel je ${meant}, met kleine letters.`
          : `Tekst hoort tussen aanhalingstekens: "${word.slice(0, 30)}".`,
      );
    }
    strangeHere();
    if (c === "+") fail("Een getal krijgt geen + ervoor.");
    if (c === ".") fail("Voor de punt in een getal hoort een cijfer, zoals in 0.5.");
    fail("Hier hoort een waarde: een tekst, een getal, true, false, null, een { of een [.");
  }

  const value = readValue(0);
  skipSpace();
  if (at < text.length) {
    strangeHere();
    fail("De JSON was al klaar. Alles vanaf hier hoort er niet bij.");
  }
  return value;
}

/** Line and column for people: both start at 1, and an emoji counts once. */
export function place(text, at) {
  const lines = text.slice(0, at).split("\n");
  return { line: lines.length, column: [...lines.at(-1)].length + 1 };
}

/** The tree as text. Without an indent everything is on one line. */
export function print(value, indent = "", margin = "") {
  if (!value.items) return value.raw;
  const [open, close] = value.type === "object" ? "{}" : "[]";
  if (value.items.length === 0) return open + close;
  const inner = margin + indent;
  const line = indent ? `\n${inner}` : "";
  const items = value.items.map(
    ({ name, value }) => line + (name === null ? "" : name + (indent ? ": " : ":")) + print(value, indent, inner),
  );
  return open + items.join(",") + (indent ? `\n${margin}` : "") + close;
}

const alphabet = new Intl.Collator("nl");

/** The same tree with the names of every object in alphabetical order. Lists keep their order: there it means something. */
export function sorted(value) {
  if (!value.items) return value;
  const items = value.items.map((item) => ({ ...item, value: sorted(item.value) }));
  if (value.type === "object") items.sort((a, b) => alphabet.compare(JSON.parse(a.name), JSON.parse(b.name)));
  return { ...value, items };
}

/** What is valid, but likely to go wrong elsewhere: numbers JavaScript rounds and names that occur twice. */
export function warnings(value) {
  const rounded = [];
  const doubles = [];
  const visit = ({ type, raw, items }) => {
    if (type === "number" && isRounded(raw)) rounded.push(raw);
    if (type === "object") {
      const seen = new Set();
      for (const { name } of items) {
        const plain = JSON.parse(name);
        if (seen.has(plain)) doubles.push(plain);
        seen.add(plain);
      }
    }
    items?.forEach((item) => visit(item.value));
  };
  visit(value);
  return { rounded, doubles };
}

function isRounded(raw) {
  const number = Number(raw);
  if (!Number.isFinite(number)) return true;
  return /^-?\d+$/.test(raw) && BigInt(raw) !== BigInt(number);
}
