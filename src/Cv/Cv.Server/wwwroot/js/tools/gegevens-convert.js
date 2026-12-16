// From CSV, JSON or YAML to one of those. In between it is always the tree of json-parser.js, which keeps every number
// and text as it was written.
import { JsonMistake, parse, print, warnings } from "./json-parser.js";
import { readTable, writeTable } from "./gegevens-csv.js";
import { Mistake, Notes } from "./gegevens-notes.js";
import { readYaml, writeYaml } from "./gegevens-yaml.js";

export const formats = { csv: "CSV", json: "JSON", yaml: "YAML" };

/** Which format a text looks like, by its first line that says something. */
export function detect(text) {
  const first = /^(?!\s*#)[^\n]*\S[^\n]*$/m.exec(text)?.[0].trim() ?? "";
  if (/^[[{]/.test(first)) return "json";
  if (/^(---|%YAML|- |-$)/.test(first) || /^("[^"]*"|'[^']*'|[^"',;\t:][^,;\t:]*):(\s|$)/.test(first)) return "yaml";
  return "csv";
}

/** Of a name that occurs twice in one object, only the last counts, as in nearly every program. */
function withoutDoubles(value, notes) {
  if (!value.items) return value;
  let items = value.items.map(({ name, value }) => ({ name, value: withoutDoubles(value, notes) }));
  if (value.type === "object") {
    const last = new Map(items.map((item) => [JSON.parse(item.name), item]));
    if (last.size < items.length) {
      const seen = new Set();
      for (const { name } of items) {
        if (seen.has(JSON.parse(name))) notes.add((some) => `Een naam staat er twee keer in dezelfde { }: ${some}. Alleen de laatste telt.`, name, "double");
        seen.add(JSON.parse(name));
      }
      items = [...last.values()];
    }
  }
  return { type: value.type, items };
}

/**
 * { from, text, file, size, notes }: the result as you see it and as it is saved. Throws a Mistake or JsonMistake, with
 * the place in the text as `at`.
 */
export function convert(source, { from = "auto", to, header = true, types = true, separator = ",", harmless = false }) {
  const notes = new Notes();
  const text = source.replace(/^\uFEFF/, "");
  if (from === "auto") {
    if (/^\s*<[?!\w]/.test(text)) throw new Mistake("Dit lijkt op XML of HTML. Dit gereedschap leest alleen CSV, JSON en YAML.", text.indexOf("<"));
    from = detect(text);
  }
  let tree;
  let size;
  if (from === "csv") ({ tree, size } = readTable(text, { header, types }, notes));
  else if (from === "json") tree = withoutDoubles(parse(text), notes);
  else tree = readYaml(text, notes);

  let result;
  if (to === "csv") result = writeTable(tree, { separator, harmless }, notes);
  else {
    const file = to === "json" ? `${print(tree, "  ")}\n` : writeYaml(tree);
    result = { text: file.slice(0, -1), file };
  }
  if (from !== "csv" && !(to === "csv" && separator === ";")) {
    for (const raw of warnings(tree).rounded)
      notes.add((some) => `Hier blijft ${some} staan zoals je het schreef, maar JavaScript en Excel ronden zo’n groot getal af. Tekst is veiliger.`, raw, "rounded");
  }
  return { from, size, ...result, notes: notes.texts };
}

export const isMistake = (error) => error instanceof Mistake || error instanceof JsonMistake;
