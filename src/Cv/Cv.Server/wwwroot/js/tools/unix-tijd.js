import { $, $$, dutch, put, run, value } from "../tool.js";

// The furthest moment a JavaScript date can hold, in milliseconds on either side of 1970.
const limit = 8.64e15;
// From here on a number is read as milliseconds: in seconds it would be the year 5138.
const looksLikeMilliseconds = 1e11;
const seconds = (time) => Math.floor(time / 1000);
const nowInSeconds = () => seconds(Date.now());

function dateText(time, timeZone) {
  const date = new Date(time);
  return date.toLocaleString("nl-NL", {
    weekday: "long",
    day: "numeric",
    month: "long",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    timeZone,
    ...(date.getUTCFullYear() < 1 && { era: "short" }),
  });
}

/** "3 dagen geleden", in the largest unit that gives at least one. */
function relative(time) {
  let amount = (time - Date.now()) / 1000;
  const steps = [
    ["second", 60],
    ["minute", 60],
    ["hour", 24],
    ["day", 30.44],
    ["month", 12],
    ["year", Infinity],
  ];
  const [unit] = steps.find(([, size]) => {
    if (Math.round(Math.abs(amount)) < size) return true;
    amount /= size;
    return false;
  });
  return new Intl.RelativeTimeFormat("nl", { numeric: "auto" }).format(Math.round(amount), unit);
}

/** The number in a text such as "1797411600", "1 797 411 600", "1.797.411.600" or "-14182940,5"; NaN for anything else. */
function readNumber(text) {
  let number = text.replace(/[\s_]/g, "").replace("−", "-");
  if (/^-?\d{1,3}([.,]\d{3}){2,}$/.test(number)) number = number.replace(/[.,]/g, "");
  return /^-?\d+([.,]\d+)?$/.test(number) ? Number(number.replace(",", ".")) : NaN;
}

/** What the field says, as { time } in milliseconds and whether it was in milliseconds, or as { problem }. */
function readStamp() {
  const text = value("stamp").trim();
  if (!text) return { problem: "Vul een tijdstempel in, of kies een datum." };
  const number = readNumber(text);
  if (Number.isNaN(number))
    return { problem: "Dit is geen getal. Een tijdstempel bestaat alleen uit cijfers, zoals 1797411600." };
  const unit = value("unit");
  const inMilliseconds = unit === "auto" ? Math.abs(number) >= looksLikeMilliseconds : unit === "milliseconds";
  const time = Math.floor(inMilliseconds ? number : number * 1000);
  if (Math.abs(time) > limit) {
    return {
      problem:
        "Dit getal is te groot: je browser rekent tot ongeveer 270.000 jaar voor en na 1970. Zijn het microseconden of nanoseconden? Haal er dan drie of zes cijfers af.",
    };
  }
  return { time, inMilliseconds };
}

/** The moment as the date field wants it, in local time; empty for a year that field cannot show. */
function fieldText(time) {
  const date = new Date(time);
  const year = date.getFullYear();
  if (year < 1 || year > 9999) return "";
  const two = (number) => String(number).padStart(2, "0");
  const day = `${String(year).padStart(4, "0")}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
  return `${day}T${two(date.getHours())}:${two(date.getMinutes())}:${two(date.getSeconds())}`;
}

// ---------- The tool ----------
let chosen = Date.now();
let valid = true;
$("#stamp").value = nowInSeconds();

run((event) => {
  const fromDate = event?.target.id === "moment";
  if (fromDate) {
    // Empty while somebody is halfway: then there is nothing to calculate yet.
    if (!value("moment")) return;
    const picked = seconds(new Date(value("moment")).getTime());
    $("#stamp").value = picked;
    $("#unit").value = picked < looksLikeMilliseconds ? "auto" : "seconds";
  }
  const { time, inMilliseconds, problem = "" } = readStamp();
  valid = !problem;
  put("problem", problem);
  put("read-as", valid ? `Gelezen als ${inMilliseconds ? "milliseconden" : "seconden"}.` : "");
  $(".time-rows").hidden = !valid;
  if (!valid) return;
  chosen = time;
  if (!fromDate) $("#moment").value = fieldText(time);
  put("local", dateText(time));
  put("utc", `${dateText(time, "UTC")} UTC`);
  put("iso", new Date(time).toISOString());
  put("relative", relative(time));
  put("seconds", seconds(time));
  put("milliseconds", time);
  showClocks();
  takeApart("own");
  readTwice();
});

$("#take-now").addEventListener("click", () => {
  $("#unit").value = "auto";
  $("#stamp").value = nowInSeconds();
  $("#stamp").dispatchEvent(new Event("input", { bubbles: true }));
});

function tick() {
  put("now", nowInSeconds());
  if (valid) put("relative", relative(chosen));
}
tick();
setInterval(tick, 1000);

// ---------- The stopwatch: this display stops and starts, the real one does not ----------
let running;
let stoppedAt = nowInSeconds();
const showWatch = () => put("watch", dutch(nowInSeconds()));
showWatch();
put("watch-note", "Zo stond hij toen je deze pagina opende. Druk op start om hem te zien lopen.");
$("#watch-button").addEventListener("click", () => {
  if (running) {
    clearInterval(running);
    running = undefined;
    stoppedAt = nowInSeconds();
    put("watch-note", "Je scherm staat stil. De stopwatch loopt gewoon door.");
  } else {
    const missed = nowInSeconds() - stoppedAt;
    running = setInterval(showWatch, 200);
    put(
      "watch-note",
      `Hij loopt. Je scherm stond ${dutch(missed)} ${missed === 1 ? "seconde" : "seconden"} stil, de stopwatch geen enkele.`,
    );
  }
  showWatch();
  put("watch-button", running ? "Stop" : "Start");
});

// ---------- Three clocks ----------
function showClocks() {
  const hours = Number(value("shift"));
  const time = Math.min(limit, Math.max(-limit, chosen + hours * 3_600_000));
  for (const clock of $$("[data-zone]")) {
    const timeZone = clock.dataset.zone;
    const text = new Date(time).toLocaleTimeString("nl-NL", { hour: "2-digit", minute: "2-digit", timeZone });
    const [hour, minute] = text.split(":").map(Number);
    $(".hour", clock).setAttribute("transform", `rotate(${(hour % 12) * 30 + minute / 2} 50 50)`);
    $(".minute", clock).setAttribute("transform", `rotate(${minute * 6} 50 50)`);
    $("[data-clock-time]", clock).textContent = text;
    $("[data-clock-day]", clock).textContent = new Date(time).toLocaleDateString("nl-NL", {
      weekday: "short",
      day: "numeric",
      month: "long",
      timeZone,
    });
  }
  put("shared-stamp", dutch(seconds(time)));
  const size = Math.abs(hours);
  put("shift-name", hours === 0 ? "Schuif een halve dag heen of terug" : `${size} uur ${hours > 0 ? "later" : "eerder"}`);
}
$("#shift").addEventListener("input", showClocks);

// ---------- A timestamp as a sum ----------
function takeApart(landmark) {
  const stamp = landmark === "own" ? seconds(chosen) : Number(landmark);
  const days = Math.floor(stamp / 86_400);
  const rest = stamp - days * 86_400;
  const hours = Math.floor(rest / 3600);
  const minutes = Math.floor((rest % 3600) / 60);
  const before =
    stamp < 0
      ? "Onder nul: zo ver moet je terug, en dan tel je vanaf middernacht weer vooruit."
      : "Zoveel hele dagen zijn er voorbij sinds 1 januari 1970.";
  const parts = {
    days: [
      `${dutch(days)} ${Math.abs(days) === 1 ? "dag" : "dagen"}`,
      `${before} Elke dag telt voor 86.400 seconden, dus dit is ${dutch(days * 86_400)}.`,
    ],
    hours: [`${hours} uur`, `Elk uur telt voor 3.600 seconden, dus dit is ${dutch(hours * 3600)}.`],
    minutes: [`${minutes} min`, `Elke minuut telt voor 60 seconden, dus dit is ${dutch(minutes * 60)}.`],
    rest: [
      `${stamp - days * 86_400 - hours * 3600 - minutes * 60} sec`,
      `Wat er dan nog over is. Tel alles op en je hebt weer ${dutch(stamp)}.`,
    ],
  };
  for (const [key, [text, explanation]] of Object.entries(parts)) {
    $(`[data-part="${key}"]`).textContent = text;
    $(`[data-explains="${key}"]`).lastChild.textContent = ` ${explanation}`;
  }
  put("landmark-text", `Samen is dat ${dutch(stamp)}: ${dateText(stamp * 1000, "UTC")} UTC.`);
  $$("[data-landmark]").forEach((button) => button.setAttribute("aria-pressed", button.dataset.landmark === landmark));
}
$("#landmarks").addEventListener("click", (event) => {
  const button = event.target.closest("[data-landmark]");
  if (button) takeApart(button.dataset.landmark);
});

// ---------- The counter of 32 bits ----------
const full = 2 ** 31 - 1;
let meter = full - 2;
function showMeter() {
  put("meter", dutch(meter));
  const bits = (meter >>> 0).toString(2).padStart(32, "0");
  $$("#bits i").forEach((bit, i) => (bit.textContent = bits[i]));
  $("#bits .sign").classList.toggle("on", meter < 0);
  const left = full - meter;
  const state =
    meter < 0
      ? "De teller is overgelopen."
      : left === 0
        ? "De teller is vol."
        : left === 1
          ? "Nog één seconde te gaan."
          : "Nog twee seconden te gaan.";
  put("meter-text", `${dateText(meter * 1000, "UTC")} UTC. ${state}`);
}
$("#meter-next").addEventListener("click", () => {
  // "| 0" keeps 32 bits, so this overflows as it does in an old program.
  meter = (meter + 1) | 0;
  showMeter();
});
$("#meter-reset").addEventListener("click", () => {
  meter = full - 2;
  showMeter();
});

// ---------- The same number, read in two ways ----------
function readTwice() {
  const stamp = seconds(chosen);
  const day = (time) =>
    new Date(time).toLocaleDateString("nl-NL", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });
  put("plain-stamp", stamp);
  put("plain-stamp-again", stamp);
  put("read-right", day(stamp * 1000));
  put("read-wrong", day(stamp));
}
