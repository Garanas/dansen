// When a cron line runs. The calendar is walked in UTC, where every day has 24 hours; only the moments themselves
// are looked up in the visitor's time zone, and that is where a time can be missing or come by twice.
import { runsOn } from "./cron-line.js";

const longest = [31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
const aMinute = 60_000;

/** False for a date no calendar has, such as 30 February. */
export function canHappen(cron) {
  const [, , day, month, weekday] = cron.fields;
  if (!day.star && !weekday.star) return true;
  return month.values.some((m) => day.values.some((d) => d <= longest[m - 1]));
}

/** The moments a wall clock shows this time: one, none when the clock skips it, two when the clock goes back over it. */
export function momentsOf({ year, month, day, hour, minute }, utc) {
  if (utc) return [Date.UTC(year, month - 1, day, hour, minute)];
  const shows = (time) => {
    const date = new Date(time);
    return date.getDate() === day && date.getHours() === hour && date.getMinutes() === minute;
  };
  const first = new Date(year, month - 1, day, hour, minute).getTime();
  if (!shows(first)) return [];
  // How far the clock goes back shortly after, if it does.
  const back = new Date(first + 180 * aMinute).getTimezoneOffset() - new Date(first).getTimezoneOffset();
  return back > 0 && shows(first + back * aMinute) ? [first, first + back * aMinute] : [first];
}

/** Every day the line runs on, from the day of `now`, for a century at most. */
function* daysOf(cron, now, utc) {
  const start = new Date(now);
  const [year, month, day] = utc
    ? [start.getUTCFullYear(), start.getUTCMonth(), start.getUTCDate()]
    : [start.getFullYear(), start.getMonth(), start.getDate()];
  const months = cron.fields[3].values;
  for (let i = 0; i < 1200; i++) {
    const first = new Date(Date.UTC(year, month + i, 1));
    if (!months.includes(first.getUTCMonth() + 1)) continue;
    const date = { year: first.getUTCFullYear(), month: first.getUTCMonth() + 1 };
    const length = new Date(Date.UTC(date.year, date.month, 0)).getUTCDate();
    for (let d = i === 0 ? day : 1; d <= length; d++) {
      const today = { ...date, day: d, weekday: (first.getUTCDay() + d - 1) % 7 };
      if (runsOn(cron, today)) yield today;
    }
  }
}

/** One day's times: [{ time, date, hour, minute, again }] in the order they happen, and the ones the clock skips. */
function timesOn(cron, date, utc) {
  const [minutes, hours] = cron.fields;
  const times = [];
  const skipped = [];
  for (const hour of hours.values) {
    for (const minute of minutes.values) {
      const moments = momentsOf({ ...date, hour, minute }, utc);
      if (moments.length === 0) skipped.push({ hour, minute });
      moments.forEach((time, i) => times.push({ time, date, hour, minute, twice: moments.length > 1, again: i > 0 }));
    }
  }
  return { date, times: times.sort((a, b) => a.time - b.time), skipped };
}

/** The first `count` times after now. */
export function nextTimes(cron, now, utc, count = 10) {
  const found = [];
  for (const date of daysOf(cron, now, utc)) {
    found.push(...timesOn(cron, date, utc).times.filter(({ time }) => time > now));
    if (found.length >= count) break;
  }
  return found.slice(0, count);
}

/** The first day within a year on which the clock skips one of the times, or shows it twice. */
export function nextClockChange(cron, now, utc) {
  if (utc) return undefined;
  for (const date of daysOf(cron, now, utc)) {
    const midnight = new Date(date.year, date.month - 1, date.day);
    if (midnight.getTime() > now + 370 * 24 * 60 * aMinute) return undefined;
    const tomorrow = new Date(date.year, date.month - 1, date.day + 1);
    if (midnight.getTimezoneOffset() === tomorrow.getTimezoneOffset()) continue;
    const { times, skipped } = timesOn(cron, date, utc);
    const twice = times.filter((time) => time.again && time.time > now);
    if (skipped.length > 0 || twice.length > 0) return { date, skipped, twice };
  }
  return undefined;
}
