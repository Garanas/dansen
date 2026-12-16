// The messages of libxml2 in plain Dutch. The original always goes along, to search for and for what is missing here.

const q = (text) => `“${text}”`;
const short = (name) => name.replace(/\{[^}]*\}/g, "");
const many = (number, one, more) => `${number} ${number === "1" ? one : more}`;

const wellFormed = [
  [/Start tag expected/, () => "Hier hoort de eerste tag te staan, en die begint met <."],
  [/Opening and ending tag mismatch: (\S+) line (\d+) and (\S+)/, ([, open, line, close]) =>
    open.toLowerCase() === close.toLowerCase()
      ? `Regel ${line} opent ${q(open)}, maar hier sluit ${q(close)}. Hoofdletters tellen mee.`
      : `Hier sluit ${q(close)}, terwijl ${q(open)} van regel ${line} nog open is. Daar ontbreekt </${open}>, of een van de twee namen klopt niet.`],
  [/Premature end of data in tag (\S+) line (\d+)/, ([, name, line]) => `Hier houdt het op, maar ${q(name)} van regel ${line} is nog open. Er ontbreekt </${name}>.`],
  [/Extra content at the end/, () => "De XML was al klaar. Er mag maar één buitenste element zijn, en daarna geen tekst meer."],
  [/AttValue: .*expected/, () => "De waarde van een attribuut staat tussen aanhalingstekens, en die moeten open én dicht."],
  [/Specification mandates value for attribute (\S+)/, ([, name]) => `Het attribuut ${q(name)} heeft geen waarde. Schrijf ${name}="…".`],
  [/Attribute (\S+) redefined/, ([, name]) => `Het attribuut ${q(name)} staat twee keer in dezelfde tag.`],
  [/Unescaped '<' not allowed/, () => "In de waarde van een attribuut mag geen <. Schrijf &lt;. Of mist er een aanhalingsteken?"],
  [/EntityRef: no name|ParseEntityRef: no name/i, () => "Een losse & mag niet. Schrijf &amp;."],
  [/EntityRef: expecting ';'/, () => "Na een & met een naam hoort een puntkomma, zoals in &amp;. Bedoel je gewoon een &, schrijf dan &amp;."],
  [/Entity '(.+)' not defined/, ([, name]) => `XML kent &${name}; niet. Alleen &amp; &lt; &gt; &quot; en &apos; zijn ingebouwd. Schrijf het teken zelf, of zijn nummer zoals &#160;.`],
  [/XML declaration allowed only/, () => "De regel <?xml …?> mag alleen helemaal vooraan staan. Er mag zelfs geen spatie of lege regel voor."],
  [/Sequence ']]>' not allowed/, () => "De tekens ]]> mogen niet in gewone tekst. Schrijf ]]&gt;."],
  [/Double hyphen within comment/, () => "In commentaar mogen geen twee streepjes achter elkaar staan."],
  [/Comment not terminated/, () => "Dit commentaar wordt nergens afgesloten met -->."],
  [/CData section not finished/, () => "Dit CDATA-blok wordt nergens afgesloten met ]]>."],
  [/StartTag: invalid element name/, () => "Na < hoort meteen een naam, en die begint niet met een cijfer of spatie. Bedoel je het teken zelf, schrijf dan &lt;."],
  [/attributes construct error/, () => "Tussen twee attributen hoort een spatie."],
  [/error parsing attribute name/, () => "Hier hoort de naam van een attribuut of het einde van de tag."],
  [/Couldn't find end of Start Tag (\S+)/, ([, name]) => `De tag ${q(name)} wordt niet afgesloten met >.`],
  [/Namespace prefix (\S+) for (\S+) on (\S+) is not defined/, ([, prefix, attribute]) => `Het voorvoegsel ${q(prefix)} van attribuut ${q(attribute)} is nergens uitgelegd. Er ontbreekt xmlns:${prefix}="…".`],
  [/Namespace prefix (\S+) on (\S+) is not defined/, ([, prefix, name]) => `Het voorvoegsel ${q(prefix)} van ${q(name)} is nergens uitgelegd. Er ontbreekt xmlns:${prefix}="…".`],
  [/invalid Char value|invalid xmlChar/, () => "Hier staat een onzichtbaar stuurteken dat niet in XML mag, ook niet als nummer."],
  [/Malformed declaration expecting version/, () => "De eerste regel moet met de versie beginnen: <?xml version=\"1.0\"?>."],
  [/amplification/, () => "Deze XML verwijst zo vaak naar zichzelf dat hij uitgeschreven enorm wordt. Zo werkt ook een bekende aanval, dus hier stop ik."],
  [/Excessive depth/, () => "Dit zit meer dan 256 lagen diep. Zo ver kijkt dit gereedschap niet."],
  [/Failed to parse QName|Empty XML namespace/, () => "Er klopt iets niet aan een naam met een dubbele punt."],
];

const types = {
  integer: "een heel getal",
  int: "een heel getal",
  long: "een heel getal",
  short: "een heel getal",
  positiveInteger: "een heel getal vanaf 1",
  nonNegativeInteger: "een heel getal vanaf 0",
  decimal: "een getal met een punt, zoals 12.50",
  double: "een getal",
  float: "een getal",
  boolean: "true of false",
  date: "een datum zoals 2026-12-21",
  dateTime: "een datum met tijd, zoals 2026-12-21T09:30:00",
  time: "een tijd zoals 09:30:00",
  anyURI: "een webadres",
  ID: "een uniek kenmerk, dat niet met een cijfer begint en nog niet eerder voorkwam",
  IDREF: "een verwijzing naar een kenmerk dat bestaat",
};

const kind = (type) => {
  const name = /'(?:xs:|\{http:\/\/www\.w3\.org\/2001\/XMLSchema\})(\w+)'/.exec(type)?.[1];
  if (types[name]) return `${types[name]} (xs:${name})`;
  return name ? `een waarde van het soort xs:${name}` : "iets anders, dat staat in het schema";
};

const expected = (list) => {
  const names = short(list).split(",").map((name) => name.trim()).map((name) => (name.startsWith("##") ? "een element van buiten dit schema" : q(name)));
  const last = names.pop();
  // libxml2 stops after ten names.
  return names.length ? `${names.join(", ")} of ${last}${names.length === 9 ? " (en misschien nog meer)" : ""}` : last;
};

// After "Element 'x': " or "Element 'x', attribute 'y': ". `own` is what it is about: the element or the attribute.
const valid = [
  [/No matching global (?:element )?declaration available for the validation root/, (_, { name, space }) =>
    `Het schema kent geen buitenste element ${q(name)}${space ? ` in de namespace ${space}. Is dit het goede schema?` : " zonder namespace. Is dit het goede schema, of mist er een xmlns?"}`],
  [/The attribute '(.+)' is required but missing/, ([, name], { own }) => `Bij ${own} ontbreekt het verplichte attribuut ${q(short(name))}.`],
  [/The attribute '(.+)' is not allowed/, ([, name]) => `Het attribuut ${q(short(name))} hoort hier niet.`],
  [/Missing child element\(s\)\.(?: Expected is (?:one of )?\( (.+) \))?/, ([, list], { own }) => `${own} is niet compleet.${list ? ` Er ontbreekt nog: ${expected(list)}.` : ""}`],
  [/This element is not expected\.(?: Expected is (?:one of )?\( (.+) \))?/, ([, list], { own }) =>
    `${own} hoort hier niet, of nog niet.${list ? ` Op deze plek mag ${expected(list)}.` : " Er mag op deze plek niets meer komen."}`],
  [/\[facet 'pattern'\] The value '([\s\S]*)' is not accepted by the pattern '([\s\S]*)'/, ([, value, pattern], { own }) => `${q(value)} heeft niet de vorm die ${own} moet hebben. Het patroon is ${pattern}`],
  [/\[facet 'enumeration'\] The value '([\s\S]*)' is not an element of the set \{([\s\S]*)\}/, ([, value, set], { own }) => `${q(value)} mag niet bij ${own}. Kies uit: ${set.replaceAll("'", "")}.`],
  [/\[facet 'maxLength'\] The value has a length of '(\d+)'.*'(\d+)'/, ([, length, most], { own }) => `${own} is te lang: ${many(length, "teken", "tekens")}, en er mogen er hoogstens ${most} zijn.`],
  [/\[facet 'minLength'\] The value has a length of '(\d+)'.*'(\d+)'/, ([, length, least], { own }) => (length === "0" ? `${own} is leeg. Er ${least === "1" ? "hoort minstens 1 teken" : `horen minstens ${least} tekens`} in.` : `${own} is te kort: ${many(length, "teken", "tekens")}, en het moeten er minstens ${least} zijn.`)],
  [/\[facet 'length'\] The value has a length of '(\d+)'.*'(\d+)'/, ([, length, exact], { own }) => `${own} heeft ${many(length, "teken", "tekens")}. Het moeten er precies ${exact} zijn.`],
  [/\[facet 'max(In|Ex)clusive'\] The value '(.*)' .*\('(.*)'\)/, ([, kind, value, limit], { own }) => `${q(value)} is te groot voor ${own}. ${kind === "In" ? `Hoogstens ${limit}` : `Het moet kleiner zijn dan ${limit}`}.`],
  [/\[facet 'min(In|Ex)clusive'\] The value '(.*)' .*\('(.*)'\)/, ([, kind, value, limit], { own }) => `${q(value)} is te klein voor ${own}. ${kind === "In" ? `Minstens ${limit}` : `Het moet groter zijn dan ${limit}`}.`],
  [/\[facet 'fractionDigits'\] The value '(.*)' .*\('(.*)'\)/, ([, value, most], { own }) => `${q(value)} heeft te veel cijfers achter de punt voor ${own}. Hoogstens ${most}.`],
  [/\[facet 'totalDigits'\] The value '(.*)' .*\('(.*)'\)/, ([, value, most], { own }) => `${q(value)} heeft te veel cijfers voor ${own}. Hoogstens ${most}.`],
  [/'([\s\S]*)' is not a valid value of (.*)\./, ([, value, type], { own }) => (value === "" ? `${own} is leeg, maar hier hoort ${kind(type)}.` : `${q(value)} past niet bij ${own}. Hier hoort ${kind(type)}.`)],
  [/value '([\s\S]*)' does not match the fixed value constraint '([\s\S]*)'/, ([, value, fixed], { own }) => `Bij ${own} staat ${q(value)}, maar het schema staat alleen ${q(fixed)} toe.`],
  [/Character content.*content type is empty|Element content.*content type is empty/, (_, { own }) => `${own} moet leeg zijn.`],
  [/Character content other than whitespace/, (_, { own }) => `In ${own} staat losse tekst. Er mogen alleen andere elementen in.`],
  [/Element content is not allowed, because the type definition is simple/, (_, { own }) => `In ${own} hoort alleen tekst, geen ander element.`],
  [/Not all fields of key identity-constraint '(.+)'/, ([, key], { own }) => `${own} mist een kenmerk dat volgens regel ${q(short(key))} verplicht is.`],
  [/Duplicate key-sequence \[(.*)\] in (?:unique|primary key|key) identity-constraint '(.+)'/, ([, value, key]) => `${value.replaceAll("'", "")} komt twee keer voor. Volgens regel ${q(short(key))} moet het uniek zijn.`],
  [/No match found for key-sequence \[(.*)\] of keyref '(.+)'/, ([, value, key]) => `${value.replaceAll("'", "")} verwijst naar iets dat er niet is (regel ${q(short(key))}).`],
  [/not 'nillable'/, (_, { own }) => `${own} mag van het schema niet met xsi:nil leeg blijven.`],
  [/xsi:type attribute does not resolve/, () => "Het soort dat bij xsi:type staat, kent het schema niet."],
  [/strict wildcard/, (_, { own }) => `Hier mag een element van buiten dit schema, maar ${own} is nergens beschreven.`],
];

const schema = [
  [/is not a schema document/, () => "Dit is geen XSD. Een XSD begint met <xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">."],
  [/Failed to load the document '(.*)' for (?:inclusion|redefinition)/, ([, file]) => `Dit schema heeft een tweede bestand nodig: ${file}. Dit gereedschap kan het niet ophalen. Plak de inhoud ervan in dit schema, in plaats van deze regel.`],
  [/The QName value '(.*)' does not resolve to a\(n\) (.*)\./, ([, name]) => `${q(short(name))} wordt gebruikt, maar staat nergens beschreven. Een tikfout, of staat het in een ander bestand?`],
  [/The content is not valid\. Expected is/, (_, { at }) => `Dit onderdeel${at ? ` (${at})` : ""} hoort hier niet, of staat op de verkeerde plek. Let ook op de volgorde.`],
  [/The attribute '(.+)' is required but missing/, ([, name], { own }) => `Bij ${own} ontbreekt ${q(name)}.`],
  [/The attribute '(.+)' is not allowed/, ([, name], { own }) => `${q(name)} mag niet bij ${own} op deze plek.`],
  [/content model is not determinist/, () => "Het schema is dubbelzinnig: bij een element valt niet te zeggen bij welke regel het hoort."],
  [/'(.+)' does already exist/, ([, name]) => `${q(name)} is twee keer beschreven.`],
  [/The value '([\s\S]*)' of the facet 'pattern' is not a valid regular expression/, ([, pattern]) => `Het patroon ${pattern} klopt niet.`],
  [/'([\s\S]*)' is not a valid value of/, ([, value], { own }) => `${q(value)} past hier niet bij ${own}.`],
];

function translate(list, original, about = {}) {
  for (const [pattern, say] of list) {
    const found = pattern.exec(original);
    if (found) return say(found, about);
  }
}

const capital = (text) => text && text.replace(/^\p{Ll}/u, (letter) => letter.toUpperCase());
const result = ({ message, line }, text, fallback) => ({ line, original: message.trim(), text: capital(text) ?? fallback });

/** After the first real mistake the parser has lost its way, so only that one counts. Unknown prefixes all count. */
export function mistakesIn(details) {
  const first = details.find(({ level }) => level === 3);
  return (first ? [first] : details.filter(({ level }) => level === 2)).map((detail) => ({
    ...result(detail, translate(wellFormed, detail.message), "Hier klopt iets niet."),
    column: detail.col,
  }));
}

// These only repeat the message before them.
const echo = /No precomputed value available|Not all fields of key|is not a valid value of the (local )?(list|union) type/;

function fromSchema(list, fallback) {
  return (details) =>
    details
      .filter(({ level, message, xpath }, i) => level > 1 && !(i > 0 && echo.test(message) && details[i - 1].xpath === xpath))
      .map((detail) => {
        const [, element = "", attribute] = /^(?:Element|element decl\.|attribute decl\.) '([^']*)'(?:, attribute '([^']*)')?/.exec(detail.message) ?? [];
        const about = {
          name: short(element),
          space: /^\{([^}]*)\}/.exec(element)?.[1],
          own: attribute ? `attribuut ${q(short(attribute))}` : q(short(element)),
          at: detail.xpath?.split("/").at(-1).replace(/\[.*/, ""),
        };
        return result(detail, translate(list, detail.message.replace(/^(?:Element|element decl\.|attribute decl\.) '[^']*'(?:, attribute '[^']*')?: /, ""), about), fallback);
      });
}

export const againstSchema = fromSchema(valid, "Dit mag niet van het schema.");
export const inSchema = fromSchema(schema, "Dit klopt niet in het schema.");
