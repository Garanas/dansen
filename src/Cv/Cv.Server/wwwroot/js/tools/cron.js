import { $, $$, put, run, value, wholeNumber } from "../tool.js";
import { CronError, eitherDay, fields, readCron, runsOn } from "./cron-line.js";
import { canHappen, nextClockChange, nextTimes } from "./cron-times.js";
import { clock, fieldInWords, months, sentence, surprises, two, weekdays } from "./cron-words.js";

const aMinute = 60_000;
const aDay = 24 * 60 * aMinute;
const inUtc = () => value("zone") === "utc";
const dateInWords = ({ year, month, day, weekday }) => `${weekdays[weekday]} ${day} ${months[month - 1]} ${year}`;

// Short enough for one line on a phone.
const dateOnBoard = ({ year, month, day, weekday }) => `${weekdays[weekday]} ${day} ${month === 3 ? "mrt" : months[month - 1].slice(0, 3)} ${year}`;

// When the list is out of date, because its first time has passed.
let refreshAt = Infinity;

function calculate(event) {
  if (event?.target.closest("#builder")) $("#line").value = built();
  else if (event?.target.id === "line") $("#often").value = "";
  showChoices();

  let cron;
  let problem = "";
  try {
    cron = readCron(value("line"));
  } catch (error) {
    if (!(error instanceof CronError)) throw error;
    problem = error.message;
  }
  $("#line").setAttribute("aria-invalid", problem !== "");
  put("line-error", problem);
  $("#cron-result").hidden = !cron;
  refreshAt = Infinity;
  if (!cron) return;
  if (cron.reboot) {
    put("sentence", "Eén keer, als de computer opstart.");
    $("#cron-schedule").hidden = true;
    showNotes(["Een tijd hoort hier niet bij: het hangt ervan af wanneer de computer aangaat. GitHub Actions kent @reboot niet."]);
    return;
  }
  $("#cron-schedule").hidden = false;
  showTimes(cron);
  takeApart(cron);
}

/** Everything that depends on what time it is now. */
function showTimes(cron) {
  const now = Date.now();
  const utc = inUtc();
  put("field-meanings", "");
  $("#field-meanings").append(...cron.fields.flatMap((field) => [make("dt", capital(field.name)), make("dd", field.raw), make("dd", fieldInWords(field))]));

  const possible = canHappen(cron);
  const times = possible ? nextTimes(cron, now, utc) : [];
  const change = possible && !cron.fields[1].every ? nextClockChange(cron, now, utc) : undefined;
  put("sentence", possible ? sentence(cron) : "Nooit. Deze datum bestaat niet.");
  $("#times-block").hidden = !possible;
  $("#times").replaceChildren(...rows(times, change, now, utc));
  put("times-zone", utc ? "De tijden zijn in UTC, met jouw tijd erachter." : `De tijden zijn in jouw tijdzone${zoneName()}.`);

  const notes = possible ? surprises(cron, utc) : ["De dag van de maand valt buiten de gekozen maand, dus het wordt nooit allebei waar. Cron zegt daar zelf niets van."];
  if (cron.nickname) notes.unshift(`${cron.nickname} is een kortere manier om ${cron.line} te schrijven. GitHub Actions kent deze namen niet.`);
  if (cron.command) notes.unshift(`Achter de vijf velden staat nog ‘${cron.command}’. Dat is de opdracht zelf; die telt voor de tijd niet mee.`);
  if (change) notes.push(aboutClockChange(change));
  showNotes(notes);
  refreshAt = times[0]?.time ?? Infinity;
}

function rows(times, change, now, utc) {
  const all = times.map((time) => ({
    at: time.time,
    cells: [
      dateOnBoard(time.date),
      clock(time.hour, time.minute),
      (utc ? `${ownTime(time.time)} bij jou, ` : "") + until(time, now, utc) + (time.twice ? `, de ${time.again ? "tweede" : "eerste"} keer dat het zo laat is` : ""),
    ],
  }));
  if (change?.skipped.length > 0) {
    const { year, month, day } = change.date;
    const at = new Date(year, month - 1, day, change.skipped[0].hour, change.skipped[0].minute).getTime();
    if (at < times.at(-1)?.time) all.push({ at, missing: true, cells: [dateOnBoard(change.date), clock(change.skipped[0].hour, change.skipped[0].minute), "deze tijd bestaat dan niet: de klok gaat vooruit"] });
  }
  return all
    .sort((a, b) => a.at - b.at)
    .map(({ cells, missing }) => {
      const row = make("tr");
      row.className = missing ? "missing" : "";
      row.append(...cells.map((text) => make("td", text)));
      return row;
    });
}

/** How long it takes: in hours within a day, and after that as people count, in days on the calendar. */
function until({ time, date }, now, utc) {
  const minutes = Math.ceil((time - now) / aMinute);
  if (minutes <= 1) return "binnen een minuut";
  if (minutes < 60) return `over ${minutes} minuten`;
  if (minutes < 24 * 60) return `over ${Math.floor(minutes / 60)} uur${minutes % 60 ? ` en ${minutes % 60} min` : ""}`;
  const today = new Date(now);
  const midnight = utc ? Date.UTC(today.getUTCFullYear(), today.getUTCMonth(), today.getUTCDate()) : Date.UTC(today.getFullYear(), today.getMonth(), today.getDate());
  const days = Math.round((Date.UTC(date.year, date.month - 1, date.day) - midnight) / aDay);
  if (days === 1) return "morgen";
  if (days < 60) return `over ${days} dagen`;
  if (days < 700) return `over ${Math.round(days / 30.44)} maanden`;
  return `over ${Math.round(days / 365.25)} jaar`;
}

/** The time of the visitor for a moment, with the day when that is another one than in UTC. */
function ownTime(time) {
  const own = new Date(time);
  return `${own.getDate() === own.getUTCDate() ? "" : `${weekdays[own.getDay()]} `}${clock(own.getHours(), own.getMinutes())}`;
}

function zoneName() {
  const zone = Intl.DateTimeFormat().resolvedOptions().timeZone;
  return zone ? ` (${zone})` : "";
}

function aboutClockChange({ date, skipped, twice }) {
  const programs = "Wat er dan gebeurt verschilt per cronprogramma";
  if (skipped.length > 0) {
    const { hour, minute } = skipped[0];
    return `Op ${dateInWords(date)} gaat de klok vooruit en bestaat ${clock(hour, minute)} niet. ${programs}: de ene slaat de taak over, de andere doet hem meteen daarna.`;
  }
  const { hour, minute } = twice[0];
  return `Op ${dateInWords(date)} gaat de klok terug en is het twee keer ${clock(hour, minute)}. ${programs}: de ene draait de taak twee keer, de andere let op en doet het één keer.`;
}

function showNotes(notes) {
  $("#notes").replaceChildren(...notes.map((note) => make("li", note)));
  $("#notes").hidden = notes.length === 0;
}

function make(name, text = "") {
  const element = document.createElement(name);
  element.textContent = text;
  return element;
}
const capital = (text) => text[0].toUpperCase() + text.slice(1);

// The other way around: choices that fill in the line.
function built() {
  const [hour, minute] = (value("at") || "00:00").split(":").map(Number);
  const often = value("often");
  const at = `${minute} ${hour}`;
  return {
    "": value("line"),
    minutes: value("each") === "1" ? "* * * * *" : `*/${value("each")} * * * *`,
    hour: `${wholeNumber("past", 0, 59)} * * * *`,
    day: `${at} * * *`,
    workday: `${at} * * 1-5`,
    week: `${at} * * ${value("on-weekday")}`,
    month: `${at} ${wholeNumber("on-day", 1, 31)} * *`,
  }[often];
}

/** Only the choices that belong to how often. */
function showChoices() {
  for (const choice of $$("[data-for]")) choice.hidden = !choice.dataset.for.split(" ").includes(value("often"));
}

// ---------- The story ----------

// The line of the visitor, as long as it has times; the story keeps the last good one.
let theirs = readCron("0 3 * * 1");
// The clock of the clerk, as if every place on earth were in UTC: here it is only about what the clock shows.
let station = Date.UTC(2027, 0, 4, 2, 58);

function takeApart(cron) {
  const parts = cron.fields.map((field) => field.raw);
  fields.forEach(({ key }, i) => {
    $(`[data-part="${key}"]`).textContent = parts[i];
    $(`[data-explains="${key}"] .now-means`)?.remove();
    const means = make("span", ` Hier staat ${parts[i]}: ${fieldInWords(cron.fields[i])}.`);
    means.className = "now-means";
    $(`[data-explains="${key}"]`).append(means);
  });
  if (cron.line === theirs.line || !canHappen(cron)) return;
  theirs = cron;
  const [first] = nextTimes(cron, Date.now(), true, 1);
  station = first.time - 2 * aMinute;
  askClerk();
}

const questions = [
  (time) => time.getUTCMinutes(),
  (time) => time.getUTCHours(),
  (time) => time.getUTCDate(),
  (time) => time.getUTCMonth() + 1,
  (time) => time.getUTCDay(),
];
const onSign = [two, two, String, (month) => months[month - 1].slice(0, 3), (weekday) => weekdays[weekday].slice(0, 2)];

/** The five windows at the time on the station clock. */
function askClerk() {
  const time = new Date(station);
  const date = { year: time.getUTCFullYear(), month: time.getUTCMonth() + 1, day: time.getUTCDate(), weekday: time.getUTCDay() };
  put("station-date", dateInWords(date));
  put("station-time", clock(time.getUTCHours(), time.getUTCMinutes()));
  put("clerk-line", theirs.line);
  const answers = questions.map((question, i) => theirs.fields[i].values.includes(question(time)));
  $$("#windows li").forEach((ticketWindow, i) => {
    ticketWindow.dataset.answer = answers[i] ? "ja" : "nee";
    $(".sign", ticketWindow).textContent = onSign[i](questions[i](time));
    $(".asks", ticketWindow).textContent = theirs.fields[i].raw;
    $(".answer", ticketWindow).textContent = answers[i] ? "ja" : "nee";
  });
  const either = eitherDay(theirs);
  const goes = answers[0] && answers[1] && runsOn(theirs, date);
  const no = answers.filter((answer) => !answer).length;
  put(
    "clerk-says",
    goes
      ? answers.every(Boolean)
        ? "Vijf keer ja. De klerk fluit: de taak vertrekt."
        : "De twee dagen mogen het samen af met één ja. De klerk fluit: de taak vertrekt."
      : `${no === 1 ? "Eén loket zegt" : `${no} loketten zeggen`} nee. De klerk gaat weer zitten.${either ? " Bij deze regel is één ja van de twee dagloketten genoeg, maar minuut, uur en maand moeten ook." : ""}`,
  );
}
for (const button of $$("[data-forward]")) {
  button.addEventListener("click", () => {
    station += Number(button.dataset.forward) * aMinute;
    askClerk();
  });
}
$("#to-next").addEventListener("click", () => {
  station = nextTimes(theirs, station, true, 1)[0].time;
  askClerk();
});

/** November 2026, when the 13th was a Friday, coloured by the two day fields. */
function showMonth() {
  const cron = readCron(`0 0 ${value("trap-day")} * ${value("trap-weekday")}`);
  put("trap-line", cron.line);
  let count = 0;
  for (const cell of $$("#trap-month [data-day]")) {
    const day = Number(cell.dataset.day);
    const goes = runsOn(cron, { day, month: 11, weekday: (day - 1) % 7 });
    cell.classList.toggle("goes", goes);
    $(".goes-text", cell).textContent = goes ? " gaat af" : "";
    count += goes;
  }
  const [byDay, byWeekday] = [!cron.fields[2].every, !cron.fields[4].every];
  let how = "Beide dagvelden laten alles door.";
  if (byDay && byWeekday) how = eitherDay(cron) ? "Eén van de twee is genoeg." : "Het eerste dagveld begint met een sterretje, en dan moeten ze allebei kloppen.";
  else if (byDay || byWeekday) how = "Er is maar één dagveld ingevuld, dus alleen dat telt.";
  put("trap-count", `${count} keer in november 2026. ${how}`);
}
$("#trap-day").addEventListener("change", showMonth);
$("#trap-weekday").addEventListener("change", showMonth);

run(calculate);
askClerk();
showMonth();
setInterval(() => Date.now() >= refreshAt && calculate(), 1000);
