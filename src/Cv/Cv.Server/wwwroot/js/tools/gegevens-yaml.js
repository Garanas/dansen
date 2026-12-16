// YAML to the tree of json-parser.js and back. The library finds the structure; the values are ours, so that a long
// number keeps all its digits and a name such as __proto__ is only a name.
import {
  DUMP_SCHEMA, NOT_RESOLVED, Schema, YAMLException, boolCoreTag, defineMappingTag, defineScalarTag, defineSequenceTag,
  floatCoreTag, intCoreTag, loadAll, mergeTag, nullCoreTag, present,
} from "../js-yaml.js";
import { Mistake } from "./gegevens-notes.js";

const most = 1_000_000;
const yaml = "tag:yaml.org,2002:";
const textNode = (text) => ({ type: "text", raw: JSON.stringify(text) });

/** A number in the spelling of JSON: no plus, no zeros in front, no 0x. */
function plainNumber(text) {
  if (/^[-+]?0[xob]/.test(text)) return String(BigInt(text.replace(/^[-+]/, "")) * (text[0] === "-" ? -1n : 1n));
  const bare = text.replace(/^\+/, "").replace(/^(-?)0+(?=\d)/, "$1");
  return /^-?\d+(\.\d+)?([eE][-+]?\d+)?$/.test(bare) ? bare : String(Number(bare));
}

const nameOf = (key) => (typeof key === "string" ? key : key?.type === "text" ? JSON.parse(key.raw) : key?.raw);

/** The rules of YAML 1.2 (core), with `<<` added because everybody uses it. */
function schemaFor(notes) {
  const scalar = ({ tagName, implicit, implicitFirstChars, resolve }, make) =>
    defineScalarTag(tagName, {
      implicit,
      implicitFirstChars,
      identify: () => false,
      resolve: (text, explicit, tag) => {
        const value = resolve(text, explicit, tag);
        return value === NOT_RESOLVED ? value : make(text, value);
      },
    });
  const number = (text, value) => {
    if (!Number.isFinite(value)) {
      notes.add((some) => `JSON en CSV kennen dit getal niet: ${some}. Het is nu tekst.`, text, "infinite");
      return textNode(text);
    }
    if (/^[-+]?0\d/.test(text))
      notes.add((some) => `Zonder aanhalingstekens is dit in YAML een getal: ${some}. De nul vooraan verdwijnt dus. Moet die blijven, zet er dan aanhalingstekens om.`, text, "zero");
    return { type: "number", raw: plainNumber(text) };
  };
  const string = {
    resolve: (text) => {
      if (/^(yes|no|on|off)$/i.test(text))
        notes.add((some, many) => `${some} ${many > 1 ? "blijven" : "blijft"} tekst, zoals in YAML 1.2. Een programma dat nog YAML 1.1 leest, maakt er true of false van.`, text, "yes or no");
      return textNode(text);
    },
    identify: () => false,
  };
  const map = {
    create: () => new Map(),
    // A name that came along with << may still be given here. Those names arrive as a string, the written ones as a value.
    has: (map, key) => map.has(nameOf(key)) && (typeof key === "string" || !map.merged?.has(nameOf(key))),
    keys: (map) => map.keys(),
    get: (map, key) => map.get(nameOf(key)),
    addPair: (map, key, value) => {
      const name = nameOf(key);
      if (name === undefined) return "complex key";
      map.set(name, value);
      if (typeof key === "string") (map.merged ??= new Set()).add(name);
      else map.merged?.delete(name);
      return "";
    },
    identify: () => false,
  };
  const list = {
    create: () => [],
    addItem: (items, value) => {
      items.push(value);
      return "";
    },
    identify: () => false,
  };
  // A label such as !Ref or !!set means something only to the program it was written for.
  const labelled = (tag) => {
    notes.add((some) => `Labels met een uitroepteken vallen weg: ${some}. De waarde blijft.`, tag.startsWith(yaml) ? `!!${tag.slice(yaml.length)}` : tag, "label");
  };
  return new Schema([
    defineScalarTag(`${yaml}str`, { ...string }),
    scalar(nullCoreTag, () => ({ type: "null", raw: "null" })),
    scalar(boolCoreTag, (_, value) => ({ type: "boolean", raw: String(value) })),
    scalar(intCoreTag, number),
    scalar(floatCoreTag, number),
    mergeTag,
    defineSequenceTag(`${yaml}seq`, list),
    defineMappingTag(`${yaml}map`, map),
    defineScalarTag("", { matchByTagPrefix: true, identify: () => false, resolve: (text, _, tag) => (labelled(tag), textNode(text)) }),
    defineSequenceTag("", { ...list, matchByTagPrefix: true, create: (tag) => (labelled(tag), []) }),
    defineMappingTag("", { ...map, matchByTagPrefix: true, create: (tag) => (labelled(tag), new Map()) }),
  ]);
}

/**
 * The tree, and a guard: an anchor that is used ten times, in an anchor that is used ten times, and so on, is a few
 * lines that unfold to billions. Every part is counted once and multiplied, so counting stays quick.
 */
function unfold(value) {
  const done = new Map();
  const visit = (value) => {
    if (typeof value === "string") return { tree: textNode(value), size: 1 };
    if (value.raw !== undefined) return { tree: value, size: 1 + value.raw.length / 50 };
    if (done.has(value)) {
      const known = done.get(value);
      if (!known) throw new Mistake("Een anker (&) wijst hier naar zichzelf. Dat kun je niet uitschrijven.");
      return known;
    }
    done.set(value, null);
    let size = 1;
    const item = (name, value) => {
      const part = visit(value);
      size += part.size;
      if (size > most) throw new Mistake("Uitgeschreven wordt dit te groot: meer dan een miljoen waarden. Verwijzingen (*) naar verwijzingen groeien hard.");
      return { name, value: part.tree };
    };
    const tree = Array.isArray(value)
      ? { type: "list", items: value.map((each) => item(null, each)) }
      : { type: "object", items: [...value].map(([name, each]) => item(JSON.stringify(name), each)) };
    const known = { tree, size };
    done.set(value, known);
    return known;
  };
  return visit(value).tree;
}

export function readYaml(text, notes) {
  let documents;
  try {
    documents = loadAll(text, { schema: schemaFor(notes) });
  } catch (error) {
    if (!(error instanceof YAMLException)) throw error;
    throw new Mistake(inDutch(error.reason, text, error.mark?.position ?? 0), error.mark?.position);
  }
  if (/^\s*#/m.test(text)) notes.add("Commentaar achter een # gaat niet mee.");
  if (documents.length > 1) notes.add(`Er staan ${documents.length} documenten in, gescheiden door ---. Ze worden samen een lijst.`);
  const tree = unfold(documents.length === 1 ? documents[0] : documents);
  if (tree.type === "text" && /^\s*[\w-]+:\S/.test(text)) notes.add("YAML leest dit als één lange tekst. Na een dubbele punt hoort een spatie.");
  return tree;
}

/** The parser's reasons in plain Dutch; the first that fits. */
const reasons = [
  [/tab characters/, "Hier springt een tab in. YAML kent daarvoor alleen spaties."],
  [/duplicated mapping key/, "Deze naam staat er al, op hetzelfde niveau. Een naam mag er maar één keer zijn."],
  [/bad indentation|deficient indentation/, "Het inspringen klopt hier niet. Wat bij elkaar hoort, begint even ver naar rechts. Een dubbele punt met een spatie in een tekst vraagt om aanhalingstekens."],
  [/multiline key|expected ':' after/, "Hier hoort een dubbele punt met een spatie na een naam. Kijk ook naar de regel erboven."],
  [/whitespace character is expected after/, "Na de dubbele punt hoort een spatie."],
  [/single quoted/, "Deze tekst begint met ' maar wordt nergens afgesloten."],
  [/double quoted/, "Deze tekst begint met \" maar wordt nergens afgesloten."],
  [/unknown escape|hexadecimal/, "Na een \\ tussen dubbele aanhalingstekens mag niet elk teken komen. Schrijf \\\\ voor een gewone \\, of neem enkele aanhalingstekens."],
  [/missed comma|but found ','/, "In deze [ ] of { } staat een komma verkeerd of ontbreekt er een."],
  [/within a flow collection/, "Een [ of { wordt nergens afgesloten."],
  [/unidentified alias/, "Deze verwijzing (*) wijst naar een anker (&) dat er niet is. Begint een tekst met een *, zet er dan aanhalingstekens om."],
  [/cannot merge|merge/, "Achter << hoort een verwijzing naar iets met namen erin."],
  [/complex key/, "Hier is een lijst of een heel blok de naam. Dat kunnen JSON en CSV niet, en dit gereedschap ook niet."],
  [/maxDepth/, "Dit zit meer dan 100 lagen diep. Zo ver kijkt dit gereedschap niet."],
  [/end of the stream or a document separator/, "Hier had het al klaar moeten zijn. Staat deze regel op de goede plek, en begint hij even ver als de rest?"],
  [/non-printable|null byte/, "Er staat een onzichtbaar stuurteken in deze tekst."],
  [/alias node|anchor/, "Er klopt iets niet aan het anker (&) of de verwijzing (*)."],
  [/directive/, "Er klopt iets niet aan de regel die met % begint."],
  [/resolve a node/, "Het label (!!) belooft iets anders dan er staat."],
];

function inDutch(reason, text, at) {
  if (/^[@`]/.test(text.slice(at))) return `Een tekst mag niet met ${text[at]} beginnen. Zet er aanhalingstekens om.`;
  return reasons.find(([pattern]) => pattern.test(reason))?.[1] ?? `Dit is geen geldige YAML. De lezer zegt: ${reason}.`;
}

/** YAML that reads the same in version 1.1 and 1.2: what one of them could mistake for something else gets quotes. */
export function writeYaml(tree) {
  const scalar = (value, tag = `${yaml}str`) => ({ kind: "scalar", tag, tagged: false, style: 1, value });
  const draw = ({ type, raw, items }) => {
    if (type === "list") return { kind: "sequence", tag: `${yaml}seq`, tagged: false, style: 1, items: items.map(({ value }) => draw(value)) };
    if (type === "object")
      return { kind: "mapping", tag: `${yaml}map`, tagged: false, style: 1, items: items.map(({ name, value }) => ({ key: scalar(JSON.parse(name)), value: draw(value) })) };
    return type === "text" ? scalar(JSON.parse(raw)) : scalar(raw, DUMP_SCHEMA.checkImplicitScalarTag(raw).tagName);
  };
  return present([{ contents: draw(tree), directives: [] }], { schema: DUMP_SCHEMA, lineWidth: -1 });
}
