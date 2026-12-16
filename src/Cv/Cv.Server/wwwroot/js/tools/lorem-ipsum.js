import { $, $$, checked, dutch, put, randomBelow, run, value, wholeNumber } from "../tool.js";

const opening = ["lorem", "ipsum", "dolor", "sit", "amet"];
const words = [
  ...opening,
  ..."consectetur adipiscing elit sed do eiusmod tempor incididunt ut labore et dolore magna aliqua enim ad minim veniam".split(
    " ",
  ),
  ..."quis nostrud exercitation ullamco laboris nisi aliquip ex ea commodo consequat duis aute irure in reprehenderit".split(" "),
  ..."voluptate velit esse cillum fugiat nulla pariatur excepteur sint occaecat cupidatat non proident sunt culpa qui".split(" "),
  ..."officia deserunt mollit anim id est laborum".split(" "),
];
const units = {
  paragraphs: { one: "alinea", many: "alinea’s", most: 100 },
  sentences: { one: "zin", many: "zinnen", most: 100 },
  words: { one: "woord", many: "woorden", most: 2000 },
};

const list = (length, make) => Array.from({ length }, (_, i) => make(i));
const counted = (count, { one, many }) => `${dutch(count)} ${count === 1 ? one : many}`;

// ---------- The tool ----------

/** Random words, never the same one twice in a row; classic starts with the five everybody knows. */
function pick(count, classic) {
  const picked = classic ? opening.slice(0, count) : [];
  while (picked.length < count) {
    const word = words[randomBelow(words.length)];
    if (word !== picked.at(-1)) picked.push(word);
  }
  return picked;
}

function sentence(classic) {
  const picked = pick(7 + randomBelow(9), classic);
  if (picked.length > 10) picked[5] += ",";
  const text = picked.join(" ");
  return `${text[0].toUpperCase()}${text.slice(1)}.`;
}

const paragraph = (length, classic) => list(length, (i) => sentence(classic && i === 0)).join(" ");

function make(unit, count, classic) {
  if (unit === "words") return [pick(count, classic).join(" ")];
  if (unit === "sentences") return [paragraph(count, classic)];
  return list(count, (i) => paragraph(4 + randomBelow(3), classic && i === 0));
}

let made = [];

// ---------- The story: which of the two makes you look at the page ----------

const choose = (buttons, chosen) => buttons.forEach((button) => button.setAttribute("aria-pressed", button === chosen));

const pages = $$("[data-page]");
const pageButtons = $$("[data-show-page]");
function showPage(chosen) {
  choose(pageButtons, chosen);
  pages.forEach((page) => (page.hidden = page.dataset.page !== chosen.dataset.showPage));
}
pageButtons.forEach((button) => button.addEventListener("click", () => showPage(button)));
$("#page-buttons").hidden = false;
showPage(pageButtons[0]);

$("#flaw").hidden = true;
$("#show-flaw").addEventListener("click", () => {
  const show = $("#flaw").hidden;
  $("#flaw").hidden = !show;
  $("#pages").classList.toggle("caught", show);
  put("show-flaw", show ? "Verberg het foutje" : "Laat het foutje zien");
});

// ---------- The story: words as bars ----------

const samples = {
  same: "Tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst tekst.",
  dutch: $("#rhythm-text").value, // Razor fills it in
};
const sampleButtons = $$("[data-sample]");

function showRhythm() {
  const found = value("rhythm-text").match(/[\p{L}\p{M}\p{N}’'-]+/gu) ?? [];
  const lengths = found.map((word) => [...word].length);
  $("#rhythm").replaceChildren(
    ...lengths.map((length) => {
      const bar = document.createElement("i");
      bar.style.width = `${length * 0.6}em`;
      return bar;
    }),
  );
  if (!found.length) return put("rhythm-facts", "Typ een paar woorden om hun ritme te zien.");
  const average = lengths.reduce((sum, length) => sum + length, 0) / found.length;
  const longest = found[lengths.indexOf(Math.max(...lengths))];
  put(
    "rhythm-facts",
    `Gemiddeld ${dutch(average, { maximumFractionDigits: 1 })} letters per woord. Het langste is “${longest}”, met ${[...longest].length}.`,
  );
}

function showSample(button) {
  choose(sampleButtons, button);
  $("#rhythm-text").value = samples[button.dataset.sample];
  showRhythm();
}

/** The start of the text the tool just made, if that is what the bars are showing. */
function showOwnText() {
  const start = made[0].split(" ").slice(0, 28).join(" ");
  const button = $('[data-sample="own"]');
  samples.own = start;
  if (button.getAttribute("aria-pressed") === "true") showSample(button);
}

sampleButtons.forEach((button) => button.addEventListener("click", () => showSample(button)));
$("#rhythm-text").addEventListener("input", () => {
  choose(sampleButtons, null);
  showRhythm();
});

// Last, because the first run tells the story too.
run((event) => {
  const unit = units[value("unit")];
  $("#amount").max = unit.most;
  const asked = Number(value("amount"));
  const count = wholeNumber("amount", 1, unit.most);
  put(
    "problem",
    asked === count ? "" : `Vul een heel getal in van 1 tot en met ${dutch(unit.most)}. Je krijgt nu ${counted(count, unit)}.`,
  );

  // Other tags around it are no reason for another text.
  if (event?.target.id !== "html") {
    made = make(value("unit"), count, checked("classic"));
    showOwnText();
  }
  put("result", checked("html") ? made.map((text) => `<p>${text}</p>`).join("\n") : made.join("\n\n"));
  const text = made.join("\n\n");
  put("summary", `${counted(text.split(/\s+/).length, units.words)}, ${dutch(text.length)} tekens`);
});
