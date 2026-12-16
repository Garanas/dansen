// A cron line in plain Dutch: one sentence for the whole, and a few words for each field.
import { eitherDay } from "./cron-line.js";

export const weekdays = ["zondag", "maandag", "dinsdag", "woensdag", "donderdag", "vrijdag", "zaterdag"];
export const months = ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];

export const two = (number) => String(number).padStart(2, "0");
export const clock = (hour, minute) => `${two(hour)}:${two(minute)}`;
const capital = (text) => text[0].toUpperCase() + text.slice(1);
const ordinal = (day) => `${day}e`;

/** "a, b en c"; a long row of evenly spaced values is cut short: "0, 7, 14, … en 56". */
export function list(values, say = String) {
  const step = values[1] - values[0];
  const regular = values.every((value, i) => i === 0 || value - values[i - 1] === step);
  if (values.length > 7 && regular) return `${values.slice(0, 3).map(say).join(", ")}, … en ${say(values.at(-1))}`;
  return values.length === 1 ? say(values[0]) : `${values.slice(0, -1).map(say).join(", ")} en ${say(values.at(-1))}`;
}

/** Neighbours together: [1, 2, 3, 6] becomes [[1, 3], [6, 6]]. */
function runs(values) {
  const found = [];
  for (const value of values) {
    if (found.length > 0 && found.at(-1)[1] === value - 1) found.at(-1)[1] = value;
    else found.push([value, value]);
  }
  return found;
}

/** The distance between the values when they fill the whole round evenly from 0, such as 0, 15, 30, 45; or 0. */
function evenStep({ values }, round) {
  const step = round / values.length;
  return values.length > 1 && values.every((value, i) => value === i * step) ? step : 0;
}

const isRange = (values) => values.length > 2 && runs(values).length === 1;

function minutesInWords(minute) {
  if (minute.every) return "elke minuut";
  if (evenStep(minute, 60)) return `elke ${evenStep(minute, 60)} minuten`;
  if (minute.values.length === 1 && minute.values[0] === 0) return "op het hele uur";
  if (isRange(minute.values)) return `op minuut ${minute.values[0]} tot en met ${minute.values.at(-1)}`;
  return `op minuut ${list(minute.values)}`;
}

/** Whole hours as stretches of time: 9-17 is "van 09:00 tot 18:00". */
function hoursInWords({ values }) {
  const stretches = runs(values);
  if (values.length > 4 && stretches.length === values.length) return `in de uren ${list(values)}`;
  return list(stretches, ([from, to]) => `van ${clock(from, 0)} tot ${clock((to + 1) % 24, 0)}`);
}

/** The time of the day. `exact` says that it reads as "om …", so that the day can go in front. */
function timeInWords(minute, hour) {
  const [first] = minute.values;
  if (minute.values.length * hour.values.length <= 6) {
    const times = hour.values.flatMap((h) => minute.values.map((m) => clock(h, m)));
    return { exact: true, text: `om ${list(times)}` };
  }
  if (minute.values.length === 1) {
    const step = evenStep(hour, 24);
    if (hour.every) return { text: `elk uur, ${first === 0 ? "op het hele uur" : `op minuut ${first}`}` };
    if (step) return { text: `elke ${step} uur, te beginnen om ${clock(0, first)}` };
    if (isRange(hour.values)) return { text: `elk uur van ${clock(hour.values[0], first)} tot en met ${clock(hour.values.at(-1), first)}` };
  }
  const minutes = minutesInWords(minute);
  if (!hour.every) return { text: `${minutes}, ${hoursInWords(hour)}` };
  return { text: minutes.startsWith("op ") ? `${minutes} van elk uur` : minutes };
}

/** The Dutch week starts on Monday, so Sunday goes last, as 7. */
const dutchWeek = ({ values }) => values.map((value) => value || 7).sort((a, b) => a - b);
const name = (weekday) => weekdays[weekday % 7];

/** "elke maandag" or "op maandag"; "maandag tot en met donderdag" for neighbours. */
function weekdaysInWords(weekday, each) {
  const values = dutchWeek(weekday);
  if (values.join() === "1,2,3,4,5") return each ? "elke werkdag (maandag tot en met vrijdag)" : "op werkdagen (maandag tot en met vrijdag)";
  if (isRange(values)) return `${each ? "elke dag van" : "van"} ${name(values[0])} tot en met ${name(values.at(-1))}`;
  return `${each ? "elke" : "op"} ${list(values, name)}`;
}

function monthDaysInWords({ values }) {
  return isRange(values) ? `van de ${ordinal(values[0])} tot en met de ${ordinal(values.at(-1))}` : `op de ${list(values, ordinal)}`;
}

const monthsInWords = ({ values }) =>
  isRange(values) ? `${months[values[0] - 1]} tot en met ${months[values.at(-1) - 1]}` : list(values, (value) => months[value - 1]);

/** The day: `each` is how it opens a sentence ("elke maandag"), otherwise it follows the time ("op maandag"). */
function dayInWords(cron, each) {
  const [, , day, month, weekday] = cron.fields;
  const inMonths = month.every ? "" : ` in ${monthsInWords(month)}`;
  if (day.every && weekday.every && !eitherDay(cron)) return each ? `elke dag${inMonths}` : inMonths.trim();
  if (day.every && !eitherDay(cron)) return weekdaysInWords(weekday, each) + inMonths;

  const date =
    day.values.length === 1 && month.values.length === 1
      ? `elk jaar op ${day.values[0]} ${months[month.values[0] - 1]}`
      : `${monthDaysInWords(day)} van ${month.every ? "elke maand" : monthsInWords(month)}`;
  if (eitherDay(cron)) return `${date}, en ook ${weekdaysInWords(weekday, true)}${inMonths}`;
  return weekday.every ? date : `${date}, maar alleen als dat ${list(dutchWeek(weekday), name).replace(" en ", " of ")} is`;
}

/** "Elke maandag om 03:00." */
export function sentence(cron) {
  const [minute, hour] = cron.fields;
  const time = timeInWords(minute, hour);
  if (!time.exact) return `${capital([time.text, dayInWords(cron, false)].filter(Boolean).join(", "))}.`;
  const day = dayInWords(cron, true);
  return `${capital(day)}${day.includes(",") ? "," : ""} ${time.text}.`;
}

/** What one field lets through: "alleen 3", "9 tot en met 17", "in stappen van 5: 0, 5, 10, … en 55". */
export function fieldInWords(field) {
  if (field.every) return { minute: "elke minuut", hour: "elk uur", month: "elke maand" }[field.key] ?? "elke dag";
  const say = { weekday: name, month: (value) => months[value - 1], day: ordinal }[field.key] ?? String;
  const values = field.key === "weekday" ? dutchWeek(field) : field.values;
  if (field.parts.some(({ step }) => step > 1)) {
    const steps = field.parts.length === 1 ? `in stappen van ${field.parts[0].step}: ` : "";
    return steps + list(values, say);
  }
  return isRange(values) ? `${say(values[0])} tot en met ${say(values.at(-1))}` : `alleen ${list(values, say)}`;
}

/** What surprises people about this line. */
export function surprises(cron, utc) {
  const [minute, hour, day, month, weekday] = cron.fields;
  const found = [];
  if (eitherDay(cron)) {
    found.push("Dag van de maand en dag van de week zijn allebei ingevuld. Dan is één van de twee genoeg: de taak draait op de datum én op de weekdag.");
  } else if (!day.every && !weekday.every) {
    found.push("Een van de dagvelden begint met een sterretje, en dan moeten ze hier allebei kloppen. Zonder dat sterretje zou één van de twee genoeg zijn. Niet elk cronprogramma maakt dit onderscheid.");
  }
  for (const [field, round, unit, each] of [[minute, 60, "minuten", "elk uur"], [hour, 24, "uur", "elke dag"], [day, 0, "dagen", "elke maand"], [month, 12, "maanden", "elk jaar"]]) {
    const { step, all } = field.parts[0];
    if (field.parts.length > 1 || !all || step === 1 || field.values.length < 2 || (round && round % step === 0)) continue;
    found.push(`*/${step} is niet precies om de ${step} ${unit}: ${each} begint het tellen opnieuw bij ${field.low}. Na ${field.values.at(-1)} komt dus weer ${field.low}.`);
  }
  if (cron.fields.some(({ parts }) => parts.some(({ open }) => open))) {
    found.push("Een beginwaarde met een stap erachter, zoals 20/15, leest GitHub Actions wel, maar niet elke cron. Met een bereik erbij (20-59/15) begrijpt iedereen het.");
  }
  if (weekday.every && day.values[0] > 28) {
    if (month.values.join() === "2") found.push("29 februari is er alleen in een schrikkeljaar. In andere jaren gebeurt er niets.");
    else if (month.values.some((value) => value === 2 || (day.values[0] === 31 && [4, 6, 9, 11].includes(value)))) {
      found.push(`Niet elke maand heeft een ${ordinal(day.values[0])}. Zo’n maand slaat cron gewoon over.`);
    }
  }
  if (utc && gapBelow(minute, hour, 5)) found.push("GitHub Actions start een geplande workflow hoogstens eens per vijf minuten. Deze regel is daar te vaak voor.");
  return found;
}

/** Whether two times can follow each other within so many minutes. */
function gapBelow({ values }, hour, least) {
  const nextHour = hour.values.some((value) => hour.values.includes((value + 1) % 24));
  return values.some((value, i) => i > 0 && value - values[i - 1] < least) || (nextHour && values[0] + 60 - values.at(-1) < least);
}
