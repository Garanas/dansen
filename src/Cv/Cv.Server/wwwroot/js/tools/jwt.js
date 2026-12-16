import { $, dutch, fromBase64, put, run, toBase64Url, value } from "../tool.js";

const units = [
  ["year", 31_557_600],
  ["day", 86_400],
  ["hour", 3600],
  ["minute", 60],
  ["second", 1],
];

/** A reason the visitor can read. */
class Unreadable extends Error {}

// The key of a festival that does not exist; the story tells it to everyone.
const festivalKey = "tent-14-blauw";
const packed = (data) => toBase64Url(JSON.stringify(data));
const headerOfHs256 = packed({ alg: "HS256", typ: "JWT" });

/** The signature of HS256: HMAC-SHA256 over the first two parts, as Base64url. */
async function stamp(payload, secret) {
  const encoder = new TextEncoder();
  const key = await crypto.subtle.importKey("raw", encoder.encode(secret), { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  const signature = await crypto.subtle.sign("HMAC", key, encoder.encode(`${headerOfHs256}.${payload}`));
  return btoa(String.fromCharCode(...new Uint8Array(signature)))
    .replaceAll("+", "-")
    .replaceAll("/", "_")
    .replace(/=+$/, "");
}

/** Every time in a token is in whole seconds since 1970. */
async function example() {
  const now = Math.floor(Date.now() / 1000);
  const payload = packed({ sub: "42", naam: "Jip", rol: "bezoeker", iat: now - 600, exp: now + 3000 });
  return `${headerOfHs256}.${payload}.${await stamp(payload, festivalKey)}`;
}

function readPart(part, name) {
  const wrong = part.search(/[^A-Za-z0-9_=+/-]/);
  if (!part) throw new Unreadable(`${name} is leeg.`);
  if (wrong >= 0) throw new Unreadable(`${name} is niet te lezen: teken ${wrong + 1} hoort niet in Base64url.`);
  let text;
  try {
    text = fromBase64(part);
  } catch {
    throw new Unreadable(`${name} is niet te lezen. Misschien is er bij het kopiëren een stuk weggevallen.`);
  }
  let data;
  try {
    data = JSON.parse(text);
  } catch {
    throw new Unreadable(`${name} is uit te pakken, maar er zit geen geldige JSON in.`);
  }
  if (data === null || typeof data !== "object" || Array.isArray(data))
    throw new Unreadable(`${name} is wel JSON, maar geen object met gegevens.`);
  return data;
}

function splitToken(text) {
  // As it stands in a header, in quotes, or broken over lines by a terminal.
  const token = text
    .trim()
    .replace(/^authorization:\s*/i, "")
    .replace(/^bearer\s+/i, "")
    .replace(/^["']|["']$/g, "")
    .replace(/\s/g, "");
  const parts = token.split(".");
  if (parts.length === 5)
    throw new Unreadable("Deze token heeft vijf delen. Dan is hij versleuteld (een JWE), en zonder sleutel niet te lezen.");
  if (parts.length < 2 || parts.length > 3) {
    throw new Unreadable(
      `Een JWT heeft drie delen met punten ertussen. Hier ${parts.length === 1 ? "staat geen enkele punt" : `staan ${parts.length} delen`}.`,
    );
  }
  return parts;
}

run(() => {
  for (const id of ["token-header", "token-payload", "token-problem", "token-state"]) put(id, "");
  $("#token-times").replaceChildren();
  put("own-lifetime", "");
  if (!value("token").trim()) return;

  const problems = [];
  const attempt = (action) => {
    try {
      return action();
    } catch (error) {
      if (!(error instanceof Unreadable)) throw error;
      problems.push(error.message);
    }
  };
  const parts = attempt(() => splitToken(value("token")));
  if (parts) {
    // One broken part does not hide the other.
    const header = attempt(() => readPart(parts[0], "De kop"));
    const payload = attempt(() => readPart(parts[1], "De inhoud"));
    if (!parts[2]) problems.push("De handtekening ontbreekt. Zo’n token mag een server nooit vertrouwen.");
    if (header) put("token-header", JSON.stringify(header, null, 2));
    if (payload) {
      put("token-payload", JSON.stringify(payload, null, 2));
      showTimes(payload);
    }
    if (header && payload) takeApart(parts, header, payload);
  }
  put("token-problem", problems.join(" "));
});

function showTimes(payload) {
  const names = { iat: "Uitgegeven", nbf: "Geldig vanaf", exp: "Verloopt" };
  for (const [claim, name] of Object.entries(names)) {
    if (!(claim in payload)) continue;
    const term = document.createElement("dt");
    const description = document.createElement("dd");
    term.textContent = name;
    description.textContent = describeTime(payload[claim]);
    $("#token-times").append(term, description);
  }

  const now = Date.now();
  const [from, until] = [timeOf(payload.nbf), timeOf(payload.exp)];
  const [text, good] =
    until && until <= now
      ? [`Verlopen, ${relative(until)}.`, false]
      : from && from > now
        ? [`Nog niet geldig. Dat begint ${relative(from)}.`, false]
        : until
          ? [`Nog niet verlopen. Dat gebeurt ${relative(until)}.`, true]
          : "exp" in payload
            ? ["De eindtijd is niet te lezen.", false]
            : ["Deze token heeft geen eindtijd en verloopt dus niet vanzelf.", false];
  put("token-state", text);
  $("#token-state").classList.toggle("ok", good);

  const [start, end] = [timeOf(payload.iat), timeOf(payload.exp)];
  if (start && end > start)
    put("own-lifetime", `De token uit het gereedschap hierboven is in totaal ${duration((end - start) / 60_000)} geldig.`);
}

/** The date of a time in a token, or null for what is no date. */
function timeOf(seconds) {
  const date = typeof seconds === "number" ? new Date(seconds * 1000) : null;
  return date && !Number.isNaN(date.getTime()) ? date : null;
}

function describeTime(seconds) {
  const date = timeOf(seconds);
  if (!date) return `${JSON.stringify(seconds)} is geen tijd in seconden`;
  const text = date.toLocaleString("nl-NL", { dateStyle: "full", timeStyle: "medium" });
  return seconds > 1e11 ? `${text}. Dit getal lijkt in milliseconden te staan; het horen seconden te zijn` : text;
}

function relative(date) {
  const seconds = (date - Date.now()) / 1000;
  const [unit, size] = units.find(([, length]) => Math.abs(seconds) >= length) ?? units.at(-1);
  return new Intl.RelativeTimeFormat("nl", { numeric: "always" }).format(Math.round(seconds / size), unit);
}

function duration(minutes) {
  const [size, one, many] =
    minutes >= 1440 ? [1440, "dag", "dagen"] : minutes >= 60 ? [60, "uur", "uur"] : [1, "minuut", "minuten"];
  const number = dutch(minutes / size, { maximumFractionDigits: 1 });
  return `${number} ${number === "1" ? one : many}`;
}

/** The story shows the token of the visitor, shortened when it is long. */
function takeApart([header, payload, signature], headerData, payloadData) {
  const short = (text, most) => (text.length > most ? `${text.slice(0, most)}…` : text);
  const parts = { header, payload, signature: signature || "(leeg)" };
  for (const [key, text] of Object.entries(parts)) $(`[data-part="${key}"]`).textContent = short(text, 160);
  const explain = (key, text) => {
    $(`[data-explains="${key}"]`).lastChild.textContent = ` ${text}`;
  };
  explain(
    "header",
    `Uitgepakt staat er ${short(JSON.stringify(headerData), 200)}. De kop vertelt met welk soort stempel het bandje is gemaakt.`,
  );
  explain(
    "payload",
    `Uitgepakt staat er ${short(JSON.stringify(payloadData), 300)}. Elk gegeven heet een claim: iets wat het bandje over jou beweert.`,
  );
}

// The wristband: the role changes, the stamp on it only when somebody sets a new one.
let onBand = $("#stamp-on").textContent;
let forged = false;
async function checkBand(secret) {
  const role = value("role");
  const payload = packed({ naam: "Jip", rol: role });
  const due = await stamp(payload, festivalKey);
  if (secret) {
    onBand = await stamp(payload, secret);
    forged = true;
  }
  if (role !== value("role")) return; // Changed again in the meantime; that check is on its way.
  const good = onBand === due;
  put("band-role", role);
  put("band-stamp", onBand.slice(0, 8));
  put("stamp-on", onBand);
  put("stamp-due", due);
  $("#door").classList.toggle("ok", good);
  $("#door").classList.toggle("wrong", !good);
  put(
    "door",
    good
      ? `De stempels zijn gelijk. Loop maar door, ${role}.`
      : secret
        ? "Een nette stempel, maar met de verkeerde sleutel gezet. Je komt er niet in."
        : forged
          ? "De stempel hoort niet bij wat er nu op het bandje staat. Je komt er niet in."
          : "De stempel hoort nog bij het oude bandje. Hier is mee geknoeid, je komt er niet in.",
  );
}
$("#role").addEventListener("change", () => checkBand());
$("#forge").addEventListener("click", () => {
  if (value("guess")) return checkBand(value("guess"));
  put("door", "Vul eerst een sleutel in.");
  $("#door").classList.remove("ok");
});

// The shorter it lasts, the less a finder can do, and the more often you need a new one.
const lifetimes = [5, 15, 60, 480, 1440, 10_080, 43_200];
function live() {
  const minutes = lifetimes[Number(value("lifetime"))];
  const bands = Math.ceil(480 / minutes);
  put("lifetime-name", duration(minutes));
  put("lifetime-finder", `kan er hoogstens ${duration(minutes)} mee rondlopen.`);
  put(
    "lifetime-owner",
    bands === 1
      ? "hebt aan één bandje genoeg voor een werkdag van acht uur."
      : `hebt op een werkdag van acht uur ${bands} bandjes nodig.`,
  );
}
$("#lifetime").addEventListener("input", live);
live();

// The example is made here, because only the browser knows what time it is. Last, because it takes a moment: everything
// listens by now, and what somebody pasted in the meantime stays.
const token = await example();
if (!value("token")) {
  $("#token").value = token;
  $("#token").dispatchEvent(new Event("input", { bubbles: true }));
}
