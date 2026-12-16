import { $, $$, dutch, hex, put, randomBelow, run, value } from "../tool.js";

const bytesOf = (text) => new TextEncoder().encode(text);
const digest = async (method, data) => new Uint8Array(await crypto.subtle.digest(method, data));
const sha256 = (text) => digest("SHA-256", bytesOf(text));
const size = (bytes) => `${dutch(bytes)} ${bytes === 1 ? "byte" : "bytes"}`;

// ---------- The tool ----------
const digits = { "SHA-1": 40, "SHA-256": 64, "SHA-384": 96, "SHA-512": 128 };
// What the tool shows now; empty while it calculates.
let current = "";
// Hashing a large file takes a while. What was asked last wins, not what is ready last.
let asked = 0;

async function calculate(event) {
  if (event?.target.id === "expected") return compare();
  if (event?.target.id === "text") $("#file").value = "";

  const file = $("#file").files[0];
  const turn = ++asked;
  $("#file-chosen").hidden = !file;
  $("#hash-error").hidden = true;
  current = "";
  if (file) {
    put("hash", "");
    put("source", `Bezig met ${file.name}…`);
  }
  try {
    const data = file ? await file.arrayBuffer() : bytesOf(value("text"));
    const made = hex(await digest(value("method"), data));
    if (turn !== asked) return;
    current = made;
    put("source", file ? `Van het bestand ${file.name}, ${size(data.byteLength)}.` : `Van de tekst, ${size(data.byteLength)}.`);
  } catch {
    if (turn !== asked) return;
    put("source", "");
    put(
      "hash-error",
      "Dit bestand kan je browser niet lezen. Misschien is het te groot, is het een map, of is het intussen veranderd.",
    );
    $("#hash-error").hidden = false;
  }
  put("hash", current);
  compare();
}

/** The hash somebody pasted, also as "sha256:…", in capitals, or as a line of sha256sum with the file name behind it. */
const pasted = () =>
  value("expected")
    .trim()
    .replace(/^sha-?\d+\s*[:=-]\s*/i, "")
    .split(/\s/)[0]
    .toLowerCase();

function compare() {
  const expected = pasted();
  const same = expected !== "" && expected === current;
  $("#verdict").classList.toggle("ok", same);
  $("#verdict").classList.toggle("different", expected !== "" && current !== "" && !same);
  put("verdict", !expected || !current ? "" : same ? "✓ Komt overeen." : `✗ Komt niet overeen. ${hint(expected)}`);
}

function hint(expected) {
  if (/[^0-9a-f]/.test(expected)) return "Een hash bestaat hier alleen uit cijfers en de letters a tot en met f.";
  if (expected.length === current.length) return "De lengte klopt, dus de inhoud is anders.";
  const other = Object.keys(digits).find((method) => digits[method] === expected.length);
  if (other) return `Dit zijn ${expected.length} tekens, dat past bij ${other}. Kies die methode.`;
  if (expected.length === 32) return "Dit zijn 32 tekens, dat past bij MD5. Die kan dit gereedschap niet berekenen.";
  return `Dit zijn ${expected.length} tekens, en ${value("method")} heeft er ${current.length}. Is hij helemaal gekopieerd?`;
}

$("#drop-file").addEventListener("click", () => {
  $("#file").value = "";
  calculate();
  $("#file").focus();
});

// ---------- The blender ----------
const ingredients = {
  letter: () => "a",
  sentence: () => "Een banaan, een appel en een handje bessen.",
  // Only the running text: the results on the page change, and then the same button would give another hash.
  story: () =>
    $$(".chapter > p")
      .map((p) => p.textContent.replace(/\s+/g, " ").trim())
      .join("\n"),
  own: () => value("text"),
};
async function blend(button) {
  $$("[data-blend]").forEach((other) => other.setAttribute("aria-pressed", other === button));
  const text = ingredients[button.dataset.blend]();
  const glass = hex(await sha256(text));
  put("blend-in", text === "" ? "(niets)" : text.length > 90 ? `${text.slice(0, 90)}…` : text);
  put("blend-size", size(bytesOf(text).length));
  put("blend-out", glass);
  shake();
}
function shake() {
  if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
  $(".blender").animate({ transform: ["none", "rotate(-3deg)", "rotate(3deg)", "none"] }, { duration: 120, iterations: 4 });
}

// ---------- One letter ----------
/** Fills an element with a hash, with every sign marked that differs from the other hash. */
function mark(element, hash, other) {
  element.replaceChildren(
    ...[...hash].map((sign, i) => {
      const part = document.createElement(sign === other[i] ? "span" : "mark");
      part.textContent = sign;
      return part;
    }),
  );
}

async function avalanche() {
  const texts = [value("first-text"), value("second-text")];
  const [first, second] = await Promise.all(texts.map(sha256));
  mark($("#first-hash"), hex(first), hex(second));
  mark($("#second-hash"), hex(second), hex(first));
  let flipped = 0;
  $$("#bits i").forEach((square, bit) => {
    const at = bit >> 3;
    const differs = ((first[at] ^ second[at]) >> (7 - (bit % 8))) & 1;
    square.classList.toggle("flipped", differs === 1);
    flipped += differs;
  });
  put(
    "flipped",
    texts[0] === texts[1]
      ? "De teksten zijn gelijk, dus de hashes ook. Geen enkele bit is anders."
      : `${flipped} van de 256 bits zijn anders. Dat is ${dutch(Math.round(flipped / 2.56))}%.`,
  );
}

/** The second text becomes the first with one other letter or digit in it. */
function changeLetter() {
  const signs = [...value("first-text")];
  const places = signs.flatMap((sign, i) => (/[a-z0-9]/i.test(sign) ? [i] : []));
  if (places.length) {
    const at = places[randomBelow(places.length)];
    const choices = [...(/\d/.test(signs[at]) ? "0123456789" : "abcdefghijklmnopqrstuvwxyz")].filter(
      (sign) => sign !== signs[at].toLowerCase(),
    );
    signs[at] = choices[randomBelow(choices.length)];
  } else {
    signs.push("a");
  }
  $("#second-text").value = signs.join("");
  avalanche();
}

// ---------- Two commits ----------
/** Git hashes the word commit, the length, a zero byte, and then the text. */
async function commitHash(content) {
  return hex(await digest("SHA-1", bytesOf(`commit ${bytesOf(content).length}\0${content}`)));
}

async function commit() {
  $('[data-part="message"]').textContent = value("commit-message");
  const made = await commitHash(`${$(".specimen").textContent}\n`);
  const next = await commitHash($("#commits").dataset.next.replace("PARENT", made));
  const was = $("#this-commit").dataset.was;
  mark($("#this-commit"), made, was);
  mark($("#next-commit"), next, $("#next-commit").dataset.was);
  put(
    "commit-text",
    made === was
      ? "Nog niets veranderd. Dit zijn de nummers die git zelf ook geeft."
      : "Twee nieuwe nummers, terwijl je maar één bericht hebt veranderd. Wat anders is dan eerst, is onderstreept.",
  );
}

// Browsers only calculate hashes on https and on localhost.
if (crypto.subtle) {
  run(calculate);
  $$("[data-blend]").forEach((button) => button.addEventListener("click", () => blend(button)));
  ["first-text", "second-text"].forEach((id) => $(`#${id}`).addEventListener("input", avalanche));
  $("#change-letter").addEventListener("click", changeLetter);
  $("#commit-message").addEventListener("input", commit);
  // A browser may put back what was typed before a reload.
  avalanche();
  commit();
} else {
  put("hash-error", "Je browser rekent alleen hashes uit op een beveiligde pagina. Open deze pagina met https.");
  $("#hash-error").hidden = false;
}
