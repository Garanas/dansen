import { $, $$, dutch, put, run, value } from "../tool.js";

const capital = (word) => word.charAt(0).toUpperCase() + word.slice(1);
const characters = (text) => [...new Intl.Segmenter("nl").segment(text)].map((part) => part.segment);
const bytes = (text) => new TextEncoder().encode(text).length;
const hasWord = (text) => /[\p{L}\p{N}]/u.test(text);

// Letters that are no plain letter with an accent, so normalize() leaves them alone.
const letters = { ß: "ss", æ: "ae", œ: "oe", ø: "o", ł: "l", đ: "d", ð: "d", þ: "th" };

/** The words of a text in plain lower case. A name in another style is cut up too: mijnHTMLPagina is three words. */
function plainWords(text) {
  const plain = text
    .replace(/[ßæœøłđðþ]/gi, (letter) => {
      const small = letters[letter.toLowerCase()];
      return letter === letter.toLowerCase() ? small : capital(small);
    })
    .normalize("NFKD")
    .replace(/\p{M}/gu, "")
    .replace(/(?<=[a-z])['’](?=[a-z])/gi, "")
    .replace(/([a-z\d])([A-Z])/g, "$1 $2")
    // The last capital of a row starts a new word, but not in a plural such as PDFs.
    .replace(/([A-Z])([A-Z](?!s(?![a-z]))[a-z])/g, "$1 $2");
  return (plain.match(/[A-Za-z\d]+/g) ?? []).map((word) => word.toLowerCase());
}

function nameStyles(words) {
  const pascal = words.map(capital).join("");
  return {
    camel: (words[0] ?? "") + words.slice(1).map(capital).join(""),
    pascal,
    snake: words.join("_"),
    constant: words.join("_").toUpperCase(),
    kebab: words.join("-"),
  };
}

function readingTime(words) {
  const seconds = Math.round((words / 240) * 60);
  if (seconds < 60) return `${seconds} ${seconds === 1 ? "seconde" : "seconden"}`;
  const minutes = Math.round(seconds / 60);
  return `ongeveer ${dutch(minutes)} ${minutes === 1 ? "minuut" : "minuten"}`;
}

// ---------- The tool ----------
run(() => {
  const text = value("source");
  const visible = characters(text);
  const wordCount = (text.match(/\S+/g) ?? []).filter(hasWord).length;
  const sentences = [...new Intl.Segmenter("nl", { granularity: "sentence" }).segment(text)].filter((part) =>
    hasWord(part.segment),
  );
  const counts = {
    words: wordCount,
    characters: visible.length,
    "without-spaces": visible.filter((character) => character.trim()).length,
    sentences: sentences.length,
    lines: text ? text.split("\n").length : 0,
    bytes: bytes(text),
  };
  for (const [id, count] of Object.entries(counts)) put(id, dutch(count));
  put("reading-time", readingTime(wordCount));

  const words = plainWords(text);
  for (const [id, name] of Object.entries(nameStyles(words))) put(id, name);
  put("name-note", nameNote(text, words));

  // The story shows the first words only: a whole page of text makes no readable name.
  if (words.length > 0) {
    const short = nameStyles(words.slice(0, 3));
    $$("[data-case]").forEach((example) => (example.textContent = short[example.dataset.case]));
  }
});

function nameNote(text, words) {
  if (!text.trim()) return "Typ een tekst om er een naam van te maken.";
  if (words.length === 0) return "Hier staan geen letters van a tot en met z of cijfers in, dus er is geen naam van te maken.";
  if (/^\d/.test(words[0])) return "Let op: in de meeste programmeertalen mag een naam niet met een cijfer beginnen.";
  return "";
}

// ---------- One capital, two meanings ----------
const compounds = {
  bommelding: { 3: "Iemand belt dat er een bom ligt.", 6: "Een ding van heer Bommel." },
  massagebed: { 7: "Hier ga je op liggen als je rug vastzit.", 5: "Heel veel mensen die samen bidden." },
  kwartslagen: { 5: "Zo draai je een kraan steeds een stukje verder open.", 6: "Laagjes kwarts in een steen." },
};
let compound = "bommelding";

function showCompound() {
  const cut = Number(value("cut"));
  const letter = document.createElement("b");
  letter.textContent = compound[cut].toUpperCase();
  $("#compound").replaceChildren(compound.slice(0, cut), letter, compound.slice(cut + 1));
  put("compound-text", compounds[compound][cut] ?? "Dit leest nergens naar. Schuif verder: er zitten twee goede plekken in.");
}
$("#cut").addEventListener("input", showCompound);
$("#compounds").addEventListener("click", (event) => {
  const button = event.target.closest("[data-compound]");
  if (!button) return;
  compound = button.dataset.compound;
  $$("[data-compound]").forEach((other) => other.setAttribute("aria-pressed", other === button));
  $("#cut").max = compound.length - 1;
  $("#cut").value = 1;
  showCompound();
});
showCompound();

// ---------- Which case is this? ----------
const questions = [
  ["background-color", "kebab-case", "De streepjes verraden het: dit is CSS."],
  [
    "getElementById",
    "camelCase",
    "Kleine letter vooraan en daarna bulten. Dit is JavaScript, waarmee je iets op een webpagina opzoekt.",
  ],
  ["created_at", "snake_case", "Laag bij de grond, met lage streepjes. Zo’n kolom staat in heel veel databases."],
  ["StringBuilder", "PascalCase", "Ook de eerste letter is een bult. Dit is een klasse, in C# en in Java."],
  ["MAX_RETRIES", "CONSTANT_CASE", "Een slang die schreeuwt: deze waarde ligt vast. Zo vaak mag iets opnieuw worden geprobeerd."],
];
let question = 0;
let firstTime = 0;
let missed = false;

function ask() {
  missed = false;
  put("quiz-count", `Naam ${question + 1} van ${questions.length}`);
  put("quiz-name", questions[question][0]);
  put("quiz-text", "");
  $("#quiz-next").hidden = true;
  $$("[data-answer]").forEach((button) => {
    button.disabled = false;
    button.setAttribute("aria-pressed", false);
  });
}
$("#quiz-answers").addEventListener("click", (event) => {
  const button = event.target.closest("[data-answer]");
  if (!button) return;
  const [, right, why] = questions[question];
  if (button.dataset.answer !== right) {
    missed = true;
    button.disabled = true;
    put("quiz-text", "Nee, die is het niet. Kijk naar de hoofdletters en de streepjes.");
    return;
  }
  if (!missed) firstTime++;
  button.setAttribute("aria-pressed", true);
  $$("[data-answer]").forEach((other) => (other.disabled = other !== button));
  const last = question === questions.length - 1;
  put("quiz-text", `Ja. ${why}${last ? ` Je had er ${firstTime} van de ${questions.length} in één keer goed.` : ""}`);
  put("quiz-next", last ? "Nog een keer" : "Volgende");
  $("#quiz-next").hidden = false;
});
$("#quiz-next").addEventListener("click", () => {
  question = (question + 1) % questions.length;
  if (question === 0) firstTime = 0;
  ask();
});
$("#wild").hidden = true;
$("#quiz").hidden = false;
ask();

// ---------- What you see and what is counted ----------
const mostPieces = 24;

function piece(character) {
  const item = document.createElement("li");
  const picture = document.createElement("b");
  if (character === "‍") picture.textContent = "lijm";
  else if (character === " ") picture.textContent = "spatie";
  // A loose accent needs something to sit on.
  else picture.textContent = /\p{M}/u.test(character) && character !== "️" ? `◌${character}` : character;
  item.append(picture, `U+${character.codePointAt(0).toString(16).toUpperCase().padStart(4, "0")}`);
  return item;
}

function showPieces() {
  const text = value("sample");
  const pieces = [...text];
  $("#pieces").replaceChildren(...pieces.slice(0, mostPieces).map(piece));
  if (pieces.length > mostPieces) {
    const rest = document.createElement("li");
    rest.textContent = `en nog ${dutch(pieces.length - mostPieces)}`;
    $("#pieces").append(rest);
  }
  put("seen", dutch(characters(text).length));
  put("units", dutch(text.length));
  put("sample-bytes", dutch(bytes(text)));
}
$("#sample").addEventListener("input", showPieces);
$("#samples").addEventListener("click", (event) => {
  const button = event.target.closest("[data-sample]");
  if (!button) return;
  $("#sample").value = button.dataset.sample;
  showPieces();
});
showPieces();
