import { $, $$, checked, dutch, escapeHtml, fromBase64, put, run, toBase64, toBase64Url, value } from "../tool.js";

/** A reason the visitor can read: what is wrong and where. */
class Unreadable extends Error {}

const bytesOf = (text) => new TextEncoder().encode(text);
const count = (number, one, many) => `${dutch(number)} ${number === 1 ? one : many}`;
/** Counts characters as people do, so an emoji is one place. */
const place = (text, index) => [...text.slice(0, index)].length + 1;

function readBase64(text) {
  // Mail programs break Base64 into lines.
  const packed = text.replace(/\s/g, "");
  const wrong = text.search(/[^A-Za-z0-9+/_=\s-]/);
  if (wrong >= 0) {
    const character = String.fromCodePoint(text.codePointAt(wrong));
    throw new Unreadable(`Op plek ${place(text, wrong)} staat “${character}”. Dat teken komt in Base64 niet voor.`);
  }
  if (/=[^=]/.test(packed)) throw new Unreadable(`Op plek ${text.indexOf("=") + 1} staat een =. Die hoort alleen aan het eind.`);
  const letters = packed.replace(/=+$/, "");
  if (letters.length % 4 === 1)
    throw new Unreadable("Er ontbreekt een stuk: de laatste letter staat alleen, en dat kan in Base64 niet.");
  try {
    // Without the padding: people often lose a = when they copy.
    return fromBase64(letters);
  } catch {
    throw new Unreadable("Dit is wel Base64, maar er zit geen tekst in. Misschien is het een plaatje of een ander bestand.");
  }
}

function readUrl(text) {
  const loose = text.search(/%(?![\da-f]{2})/i);
  if (loose >= 0)
    throw new Unreadable(
      `Op plek ${place(text, loose)} staat een % zonder twee hexadecimale cijfers erachter. Een los procentteken schrijf je als %25.`,
    );
  return text.replaceAll("+", " ").replace(/(%[\da-f]{2})+/gi, (codes, _, index) => {
    try {
      return decodeURIComponent(codes);
    } catch {
      throw new Unreadable(
        `Vanaf plek ${place(text, index)} staat ${codes.length > 24 ? `${codes.slice(0, 24)}…` : codes}. Dat is geen tekst in UTF-8.`,
      );
    }
  });
}

/** Without a < there are no elements, so the browser only reads the entities. */
function readHtml(text) {
  const reader = document.createElement("div");
  reader.innerHTML = text.replaceAll("<", "&lt;");
  return reader.textContent;
}

const kinds = {
  // Reading takes both alphabets, so the box only matters for what is written.
  base64: { write: (text) => (checked("url-safe") ? toBase64Url : toBase64)(text), read: readBase64 },
  url: { write: encodeURIComponent, read: readUrl },
  html: { write: escapeHtml, read: readHtml },
};

// What was typed last stays as it is; the other side follows, also when the kind changes.
let source = "plain";
run((event) => {
  if (event?.target.id === "plain" || event?.target.id === "encoded") source = event.target.id;
  // Who ticks the box wants to see it happen, also after pasting Base64.
  if (event?.target.id === "url-safe" && value("plain")) source = "plain";
  $("#for-base64").hidden = value("kind") !== "base64";
  const { write, read } = kinds[value("kind")];
  put("problem", "");
  try {
    if (source === "encoded") {
      $("#plain").value = read(value("encoded"));
    } else {
      // Half an emoji: JavaScript can hold it, UTF-8 cannot.
      const half = value("plain").search(/\p{Surrogate}/u);
      if (half >= 0)
        throw new Unreadable(`Op plek ${place(value("plain"), half)} staat een half teken, misschien een afgebroken emoji.`);
      $("#encoded").value = write(value("plain"));
    }
  } catch (error) {
    if (!(error instanceof Unreadable)) throw error;
    $(source === "encoded" ? "#plain" : "#encoded").value = "";
    put("problem", error.message);
  }
  ownSize();
});

/** The text of the visitor as an example of "a third more". */
function ownSize() {
  const size = bytesOf(value("plain")).length;
  put(
    "own-size",
    size
      ? `Jouw tekst hierboven is ${count(size, "byte", "bytes")} en wordt in Base64 ${count(Math.ceil(size / 3) * 4, "teken", "tekens")}.`
      : "",
  );
}

// Three characters, their bits, and the same bits in groups of six.
const element = (name, className, ...children) => {
  const made = document.createElement(name);
  made.className = className;
  made.append(...children);
  return made;
};
const tinted = (made, tint) => {
  made.dataset.tint = tint;
  return made;
};

/** At most three bytes as Repack.razor draws them. */
function pack(bytes) {
  const letters = toLetters(bytes.map(({ byte }) => byte));
  const bits = bytes.map(({ byte }) => byte.toString(2).padStart(8, "0")).join("");
  const filled = Math.ceil(bits.length / 6) * 6;
  const cells = bytes.map(({ character, byte }, i) =>
    tinted(element("div", "repack-byte", element("b", "", character), element("span", "", byte)), i + 1),
  );
  if (bytes.length < 3) {
    const gap = element("div", "repack-byte empty", "leeg");
    gap.style.gridColumn = `span ${(3 - bytes.length) * 8}`;
    cells.push(gap);
  }
  for (let i = 0; i < 24; i++) {
    cells.push(
      i < bits.length ? tinted(element("i", "", bits[i]), Math.floor(i / 8) + 1) : element("i", "empty", i < filled ? "0" : ""),
    );
  }
  for (let i = 0; i < 4; i++) {
    const six = bits.padEnd(filled, "0").slice(i * 6, i * 6 + 6);
    cells.push(element("div", "repack-six", element("span", "", six ? parseInt(six, 2) : "leeg"), element("b", "", letters[i])));
  }
  const drawn = element("div", "repack", ...cells);
  drawn.setAttribute("aria-hidden", "true");
  return drawn;
}
const toLetters = (bytes) => btoa(String.fromCharCode(...bytes));

function repack() {
  const characters = [...value("three").replace(/\p{Surrogate}/gu, "")].slice(0, 3);
  const bytes = characters.flatMap((character) => [...bytesOf(character)].map((byte) => ({ character, byte })));
  const packs = [];
  for (let i = 0; i < bytes.length; i += 3) packs.push(pack(bytes.slice(i, i + 3)));
  $("#packs").replaceChildren(...packs);
  if (!bytes.length) return put("packs-text", "Typ iets om het in stukjes te zien.");
  const letters = toLetters(bytes.map(({ byte }) => byte));
  const padding = letters.match(/=*$/)[0].length;
  put(
    "packs-text",
    `${count(characters.length, "teken is", "tekens zijn")} hier ${count(bytes.length, "byte", "bytes")}, en dat worden ${letters.length} letters: ${letters}.` +
      (padding ? " De = is opvulling; daarover gaat het volgende stuk." : "") +
      ([...value("three")].length > 3 ? " Ik gebruik alleen de eerste drie tekens." : ""),
  );
}
$("#three").addEventListener("input", repack);
$$("[data-three]").forEach((button) =>
  button.addEventListener("click", () => {
    $("#three").value = button.dataset.three;
    repack();
  }),
);
repack();

// Every three bytes fill a box of four; the rest of the last box is padding.
function fill() {
  const word = "Stationsklok".slice(0, Number(value("bytes")));
  const letters = toBase64(word);
  const padding = letters.length - letters.replaceAll("=", "").length;
  $("#tiles-in").replaceChildren(...[...word].map((letter) => element("i", "", letter)));
  $("#tiles-out").replaceChildren(...[...letters].map((letter) => element("i", letter === "=" ? "filler" : "", letter)));
  put(
    "tiles-text",
    `${count(word.length, "byte wordt", "bytes worden")} ${letters.length} tekens, ${padding ? `waarvan ${padding} keer opvulling` : "precies vol, zonder opvulling"}.`,
  );
}
$("#bytes").addEventListener("input", fill);
fill();

// The box from the last chapter starts closed, but without a script it lies open.
const unpacked = $("#box-text");
const contents = [...unpacked.childNodes];
const toggle = $("#open-box");
let open = true;
function turn() {
  open = !open;
  unpacked.replaceChildren(...(open ? contents : ["Wat zou hierin staan?"]));
  toggle.textContent = open ? "Doe weer dicht" : "Maak open zonder sleutel";
}
toggle.addEventListener("click", turn);
toggle.hidden = false;
turn();
