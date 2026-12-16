import { $, checked, dutch, put, randomBelow, run, value } from "../tool.js";
import { words } from "./wachtwoord-woorden.js";

const signs = {
  lower: "abcdefghijklmnopqrstuvwxyz",
  capitals: "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
  digits: "0123456789",
  symbols: "!#$%&*+-=?@_",
};
const draw = (signsToUse, size) => Array.from({ length: size }, () => signsToUse[randomBelow(signsToUse.length)]);

/** Draws again until every kind is there: putting one of each in by force would make some passwords likelier. */
function password(kinds, size) {
  const all = kinds.join("");
  let made;
  do made = draw(all, size);
  while (!kinds.every((kind) => made.some((sign) => kind.includes(sign))));
  return made;
}

// The last password the tool made; the lock in the story can show it.
let own;

function strength(size, choices) {
  const bits = size * Math.log2(choices);
  const verdict =
    bits >= 80
      ? "Vanaf 80 bits is raden onhaalbaar."
      : bits >= 60
        ? "Dat is redelijk. Vanaf 80 bits is raden onhaalbaar."
        : "Dat is te raden als een lijst met wachtwoorden uitlekt. Maak het langer.";
  return `Ongeveer ${Math.round(bits)} bits toeval: ${size} tekens, elk uit ${choices} mogelijkheden. ${verdict}`;
}

// ---------- Numbers in words ----------
const names = ["", "duizend", "miljoen", "miljard", "biljoen", "biljard", "triljoen", "triljard", "quadriljoen"];
const rounded = (number) => dutch(Number(number.toPrecision(2)));
const thousands = (number) => Math.floor(Math.log10(number) / 3);
const hasName = (number) => thousands(number) < names.length;
function large(number) {
  const step = thousands(number);
  if (step < 2) return dutch(number < 100 ? Number(number.toPrecision(2)) : Math.round(number));
  return hasName(number)
    ? `${rounded(number / 1000 ** step)} ${names[step]}`
    : `een getal van ${Math.floor(Math.log10(number)) + 1} cijfers`;
}

const minute = 60;
const hour = 60 * minute;
const day = 24 * hour;
const year = 365.25 * day;
function duration(seconds) {
  if (seconds < 1) return "minder dan een seconde";
  if (seconds < 1.95) return "1 seconde";
  if (seconds < 2 * minute) return `${rounded(seconds)} seconden`;
  if (seconds < 2 * hour) return `${rounded(seconds / minute)} minuten`;
  if (seconds < 2 * day) return `${rounded(seconds / hour)} uur`;
  if (seconds < 2 * year) return `${rounded(seconds / day)} dagen`;
  const years = Number((seconds / year).toPrecision(2));
  return years > 13.8e9 ? "langer dan het heelal bestaat" : `${large(years)} jaar`;
}

// ---------- The lock: a wheel for every sign ----------
const wheelSigns = {
  digits: signs.digits,
  lower: signs.lower,
  letters: signs.lower + signs.capitals + signs.digits,
  all: Object.values(signs).join(""),
};
let lock = { signs: signs.digits, standing: [..."407"] };

function wheel(sign, onWheel) {
  const at = onWheel.indexOf(sign);
  const element = document.createElement("span");
  element.className = "wheel";
  for (const [tag, turn] of [
    ["i", -1],
    ["b", 0],
    ["i", 1],
  ]) {
    const face = document.createElement(tag);
    face.textContent = onWheel.at((at + turn) % onWheel.length);
    element.append(face);
  }
  return element;
}

function showLock() {
  const { standing, signs: onWheel } = lock;
  put("wheel-count", standing.length);
  $("#lock-wheels").replaceChildren(...standing.map((sign) => wheel(sign, onWheel)));
  const positions = onWheel.length ** standing.length;
  put("lock-time", capital(duration(positions / Number(value("guesser")))));
  const amount = hasName(positions) ? `${capital(large(positions))} standen.` : `Het aantal standen is ${large(positions)}.`;
  put("lock-text", `${amount} Zo lang duurt het om ze allemaal te proberen; gemiddeld is het halverwege raak.`);
}
const capital = (text) => text[0].toUpperCase() + text.slice(1);

/** Another kind of wheel: every wheel gets a new sign. */
function buildLock() {
  const kind = value("wheel-kind");
  if (kind === "own" && own) {
    lock = { ...own };
    $("#wheels").value = own.standing.length;
  } else {
    const onWheel = wheelSigns[kind] ?? signs.digits;
    lock = { signs: onWheel, standing: draw(onWheel, Number(value("wheels"))) };
  }
  showLock();
}

/** More or fewer wheels: those that stay keep their sign. */
function resizeLock() {
  const size = Number(value("wheels"));
  const missing = Math.max(0, size - lock.standing.length);
  lock.standing = [...lock.standing.slice(0, size), ...draw(lock.signs, missing)];
  showLock();
}
$("#wheel-kind").addEventListener("change", buildLock);
$("#wheels").addEventListener("input", resizeLock);
$("#guesser").addEventListener("change", showLock);

// ---------- Words by dice ----------
const enough = 6;
function throwWord() {
  const dice = Array.from({ length: 3 }, () => randomBelow(6));
  const line = document.createElement("li");
  const thrown = document.createElement("span");
  thrown.className = "dice";
  thrown.ariaHidden = "true";
  thrown.append(
    ...dice.map((die) => {
      const face = document.createElement("i");
      face.className = "die";
      face.dataset.pips = die + 1;
      return face;
    }),
  );
  const word = document.createElement("b");
  word.textContent = words[dice[0] * 36 + dice[1] * 6 + dice[2]];
  line.append(thrown, word);
  $("#thrown").append(line);
  showWords();
}
function showWords() {
  const count = $("#thrown").children.length;
  put("short-list", duration(words.length ** count / 1e11));
  put("long-list", duration(7776 ** count / 1e11));
  $("#throw").disabled = count >= enough;
  $("#throw").textContent = count >= enough ? "Zes is genoeg" : "Gooi een woord erbij";
}
$("#throw").addEventListener("click", throwWord);
$("#throw-again").addEventListener("click", () => {
  $("#thrown").replaceChildren();
  throwWord();
});
showWords();

// A browser may put back what was chosen before a reload, so the lock follows its fields from the start.
buildLock();
run(() => {
  const size = Number(value("size"));
  put("chosen-size", size);
  const kinds = Object.keys(signs)
    .filter(checked)
    .map((kind) => (checked("no-lookalikes") ? signs[kind].replace(/[lI1O0]/g, "") : signs[kind]));
  put("password-error", kinds.length ? "" : "Kies minstens één soort teken, anders valt er niets te loten.");
  if (!kinds.length) {
    put("password", "");
    put("strength", "");
    return;
  }
  own = { signs: kinds.join(""), standing: password(kinds, size) };
  put("password", own.standing.join(""));
  put("strength", strength(size, own.signs.length));
  if ($("#wheel-kind").value === "own") buildLock();
});
