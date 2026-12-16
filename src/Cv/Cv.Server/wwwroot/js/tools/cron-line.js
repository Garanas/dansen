// Reading a cron line as Vixie cron and its successor cronie do: five fields, or a name such as @daily.

const days = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];
const months = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

export const fields = [
  { key: "minute", name: "minuut", low: 0, high: 59, allowed: "0 tot en met 59" },
  { key: "hour", name: "uur", low: 0, high: 23, allowed: "0 tot en met 23" },
  { key: "day", name: "dag van de maand", low: 1, high: 31, allowed: "1 tot en met 31" },
  { key: "month", name: "maand", low: 1, high: 12, names: months, allowed: "1 tot en met 12, of JAN tot en met DEC" },
  { key: "weekday", name: "dag van de week", low: 0, high: 7, names: days, allowed: "0 tot en met 7 (0 en 7 zijn zondag), of SUN tot en met SAT" },
];
const places = ["eerste", "tweede", "derde", "vierde", "vijfde"];

const nicknames = {
  "@yearly": "0 0 1 1 *",
  "@annually": "0 0 1 1 *",
  "@monthly": "0 0 1 * *",
  "@weekly": "0 0 * * 0",
  "@daily": "0 0 * * *",
  "@midnight": "0 0 * * *",
  "@hourly": "0 * * * *",
};

/** What is wrong with a line, in words for the visitor. */
export class CronError extends Error {}

/**
 * The line as { fields, line, command, nickname }, or { reboot: true } for @reboot.
 * A field is { raw, parts, values, star, every }: `star` is how cron looks at it (the field starts with a *),
 * `every` is whether it lets everything through.
 */
export function readCron(text) {
  const words = unwrap(text).split(/\s+/).filter(Boolean);
  if (words.length === 0) throw new CronError("Typ een cronregel, bijvoorbeeld 0 3 * * 1.");
  if (words[0].startsWith("@")) return readNickname(words);
  if (/^(CRON_)?TZ=/i.test(words[0])) {
    throw new CronError(`Haal ${words[0]} weg. In een crontab staat de tijdzone op een eigen regel, en hier kies je haar hieronder.`);
  }
  const looksLikeField = (word) => /^([\d*?,/#~LWH-]|sun|mon|tue|wed|thu|fri|sat|jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)+$/i.test(word);
  if (words.length < 5) {
    throw new CronError(
      `Ik zie ${words.length} ${words.length === 1 ? "veld" : "velden"}, en het moeten er vijf zijn: minuut, uur, dag van de maand, maand en dag van de week.`,
    );
  }
  if ((words.length === 6 || words.length === 7) && words.every(looksLikeField)) {
    throw new CronError(
      `Dit zijn ${words.length === 6 ? "zes" : "zeven"} velden. Zo schrijft bijvoorbeeld Quartz het, met de seconden vooraan. Dit gereedschap leest de gewone vorm met vijf velden, en gokt liever niet wat de rest betekent.`,
    );
  }
  return {
    line: words.slice(0, 5).join(" "),
    command: words.slice(5).join(" "),
    fields: words.slice(0, 5).map(readField),
  };
}

/** People also paste a line of a GitHub workflow: - cron: '0 3 * * 1'. */
function unwrap(text) {
  const line = text.trim().replace(/^(-\s*)?cron:\s*/i, "");
  const quoted = /^(["'`])(.*?)\1\s*(#.*)?$/.exec(line);
  return quoted ? quoted[2] : line;
}

function readNickname([name, ...command]) {
  const nickname = name.toLowerCase();
  if (nickname === "@reboot") return { reboot: true, nickname };
  if (nickname === "@every") {
    throw new CronError("@every komt uit de programmeertaal Go en bestaat niet in gewone cron. Gebruik bijvoorbeeld */5 * * * * voor elke vijf minuten.");
  }
  const line = nicknames[nickname];
  if (!line) throw new CronError(`${name} ken ik niet. Wel: ${Object.keys(nicknames).join(", ")} en @reboot.`);
  return { ...readCron(line), command: command.join(" "), nickname };
}

function readField(raw, index) {
  const field = fields[index];
  const fail = (why) => {
    throw new CronError(`Het ${places[index]} veld (${field.name}) is ‘${raw}’. ${why}`);
  };
  const parts = raw.split(",").map((part) => readPart(part, field, fail));
  const values = new Set();
  for (const { from, to, step } of parts) {
    for (let value = from; value <= to; value += step) values.add(field.key === "weekday" ? value % 7 : value);
  }
  const size = field.key === "weekday" ? 7 : field.high - field.low + 1;
  return {
    ...field,
    raw,
    parts,
    values: [...values].sort((a, b) => a - b),
    star: raw.startsWith("*"),
    every: values.size === size,
  };
}

function readPart(part, field, fail) {
  refuseDialects(part, field, fail);
  if (part === "") fail("Er staat een komma te veel.");
  const [range, step, ...rest] = part.split("/");
  if (rest.length > 0) fail("Er mag maar één schuine streep in een stuk staan.");
  if (step !== undefined && !(/^\d+$/.test(step) && Number(step) > 0)) fail("Achter de schuine streep hoort een getal van 1 of meer.");

  const [first, last, ...more] = range.split("-");
  if (more.length > 0) fail(`Een bereik schrijf je als twee waarden met één streepje ertussen. Toegestaan: ${field.allowed}.`);
  const open = step !== undefined && last === undefined && range !== "*";
  const from = range === "*" ? field.low : readValue(first, field, fail);
  const to = range === "*" || open ? field.high : last === undefined ? from : readValue(last, field, fail);
  // "FRI-SUN" is clear enough to people, but for cron it runs from 5 down to 0.
  if (from > to) {
    const sunday = field.key === "weekday" && to === 0;
    fail(`Het bereik loopt van hoog naar laag. ${sunday ? `Schrijf ${from}-7: zondag is ook 7.` : `Splits het met een komma: ${from}-${field.key === "weekday" ? 6 : field.high},${field.low}-${to}.`}`);
  }
  return { from, to, step: Number(step ?? 1), open, all: range === "*" };
}

function readValue(text, field, fail) {
  const named = field.names?.indexOf(text.toLowerCase()) ?? -1;
  if (named >= 0) return named + field.low;
  const value = /^\d{1,4}$/.test(text) ? Number(text) : NaN;
  if (!(value >= field.low && value <= field.high)) fail(`Toegestaan: ${field.allowed}.`);
  return value;
}

/** Signs that other programs know and the five-field form does not. Saying so beats guessing. */
function refuseDialects(part, field, fail) {
  const dialect = "Dat kent bijvoorbeeld Quartz, maar de gewone cron met vijf velden niet.";
  if (part.includes("?")) fail(`Het vraagteken betekent ‘maakt niet uit’. ${dialect} Schrijf een *.`);
  if (part.includes("#")) fail(`Met # kies je de zoveelste weekdag van de maand. ${dialect}`);
  if (/^(\d+|[a-z]{3})?L(-\d+)?$/i.test(part)) fail(`De L betekent ‘de laatste’. ${dialect}`);
  if (/^(\d+|L)W$/i.test(part)) fail(`De W betekent ‘de dichtstbijzijnde werkdag’. ${dialect}`);
  if (part.includes("~")) fail("Met ~ kiest cron zelf een willekeurige waarde. Dat kunnen maar een paar cronprogramma’s, en welke waarde het wordt is niet te voorspellen.");
  if (/^H\b/i.test(part)) fail("De H is van Jenkins, dat er zelf een vaste waarde voor kiest. Gewone cron kent hem niet.");
}

/** Both days filled in, and neither starts with a *: then one of the two is enough. */
export const eitherDay = ({ fields: [, , day, , weekday] }) => !day.star && !weekday.star;

/** Whether the line runs on this day. `weekday` is 0 for Sunday. */
export function runsOn(cron, { day, month, weekday }) {
  const [, , days, months, weekdays] = cron.fields;
  if (!months.values.includes(month)) return false;
  const [byDay, byWeekday] = [days.values.includes(day), weekdays.values.includes(weekday)];
  return eitherDay(cron) ? byDay || byWeekday : byDay && byWeekday;
}
