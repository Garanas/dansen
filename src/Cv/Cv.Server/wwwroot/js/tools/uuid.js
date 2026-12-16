import { $, checked, dutch, hex, put, run, value, wholeNumber } from "../tool.js";

/** A UUID as RFC 9562 describes it: version 4 is random, version 7 starts with the time in milliseconds. */
function uuid(version, time = Date.now()) {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  if (version === 7) {
    for (let i = 5; i >= 0; i--) {
      bytes[i] = time % 256;
      time = Math.floor(time / 256);
    }
  }
  bytes[6] = (bytes[6] & 0x0f) | (version << 4);
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  return hex(bytes).replace(/^(.{8})(.{4})(.{4})(.{4})/, "$1-$2-$3-$4-");
}

run(() => {
  const version = Number(value("version"));
  const made = Array.from({ length: wholeNumber("count", 1, 500) }, () => uuid(version));
  put(
    "result",
    made
      .map((id) => (checked("upper") ? id.toUpperCase() : id))
      .map((id) => (checked("braces") ? `{${id}}` : id))
      .join("\n"),
  );
  takeApart(made[0], version);
});

/** The story shows the first UUID the tool made. */
function takeApart(id, version) {
  const parts = { start: id.slice(0, 13), version: id[14], middle: id.slice(15, 18), variant: id[19], end: id.slice(20) };
  for (const [key, text] of Object.entries(parts)) $(`[data-part="${key}"]`).textContent = text;
  const made = new Date(parseInt(id.slice(0, 13).replace("-", ""), 16));
  $('[data-explains="start"]').lastChild.textContent =
    version === 7
      ? ` Bij versie 7 is dit de tijd in milliseconden. Reken je het terug, dan staat er ${made.toLocaleString("nl-NL", { dateStyle: "long", timeStyle: "medium" })}.`
      : " Bij versie 4 is dit stuk puur toeval. Kies je hierboven versie 7, dan staat hier de tijd.";
  $('[data-explains="version"]').lastChild.textContent =
    ` Dit ene cijfer vertelt welk recept is gebruikt. Hier is dat versie ${version}.`;
}

// How likely two are the same: 1 - e^(-n² / 2·2^122), the birthday problem.
const names = ["duizend", "miljoen", "miljard", "biljoen", "biljard", "triljoen"];
function chance() {
  const power = Number(value("amount"));
  put("amount-name", `${dutch(10 ** (power % 3))} ${names[Math.floor(power / 3) - 1]}`);
  const p = -Math.expm1(-(10 ** (2 * power)) / 2 ** 123);
  $("#chance-bar").style.width = `${p * 100}%`;
  put(
    "chance-text",
    p > 0.999
      ? "Nu zit er vrijwel zeker een dubbele bij."
      : p > 0.001
        ? `De kans dat er twee gelijk zijn is ${dutch(p * 100, { maximumFractionDigits: 1 })}%.`
        : `De kans dat er twee gelijk zijn is ongeveer 1 op ${large(1 / p)}.`,
  );
}

function large(number) {
  const step = Math.floor(Math.log10(number) / 3);
  if (step < 1) return dutch(Math.round(number));
  return step <= names.length
    ? `${dutch(Math.round(number / 1000 ** step))} ${names[step - 1]}`
    : `een getal met ${Math.floor(Math.log10(number))} nullen`;
}
$("#amount").addEventListener("input", chance);
chance();

// Two shelves in order. Every click puts one UUID of each version where it belongs.
let clock = Date.now() - 1e9;
const shelves = [4, 7].map((version) => ({
  version,
  books: Array.from({ length: 11 }, () => uuid(version, (clock += 1e6))).sort(),
}));
function show(added = []) {
  shelves.forEach(({ version, books }, i) => {
    $(`#shelf-${version}`).replaceChildren(
      ...books.map((id) => {
        const book = document.createElement("i");
        // Only to make it look like a shelf: the order is in the position, not in the height.
        book.style.height = `${45 + (parseInt(id.slice(-2), 16) / 255) * 50}%`;
        book.className = id === added[i] ? "new" : "";
        return book;
      }),
    );
    if (added[i]) {
      const moved = books.length - 1 - books.indexOf(added[i]);
      put(
        `moved-${version}`,
        moved === 0 ? "Achteraan gezet, niets verschoven." : `${moved} ${moved === 1 ? "boek" : "boeken"} verschoven.`,
      );
    }
  });
}
$("#add-book").addEventListener("click", () => {
  clock += 1e6;
  const added = shelves.map((shelf) => {
    if (shelf.books.length >= 24) shelf.books.shift();
    const id = uuid(shelf.version, clock);
    shelf.books = [...shelf.books, id].sort();
    return id;
  });
  show(added);
});
show();
