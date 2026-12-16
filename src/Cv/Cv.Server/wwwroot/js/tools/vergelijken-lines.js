// Two texts per line: what to show side by side, what only seems equal, and the patch.
import { diff } from "./vergelijken-diff.js";

/** The lines of a text as git counts them: \n ends a line, and a \r before it belongs to the line. */
export function linesOf(text) {
  const lines = text.split("\n");
  const ended = lines.at(-1) === "";
  if (ended) lines.pop();
  return { lines, ended };
}

/**
 * Compares two texts. Gives the rows to show, [{ a, b, equal, marks, unseen }] with the numbers of the lines, and the
 * lines with what changed. `marks` are the changed pieces of both lines, `unseen` what one can't see.
 */
export function compare(before, after, { ignoreSpace, ignoreCase }) {
  const [a, b] = [linesOf(before), linesOf(after)];
  const plain = (text) => {
    const spaced = ignoreSpace ? text.replace(/\s+/g, "") : text;
    return ignoreCase ? spaced.toLowerCase() : spaced;
  };
  // A last line without a line end is another line, also for git. Not when white space doesn't count.
  const keys = ({ lines, ended }) => lines.map((line, i) => plain(line) + (ended || ignoreSpace || i < lines.length - 1 ? "" : "\n"));
  const { removed, added, shortest } = diff(keys(a), keys(b));

  const rows = [];
  let [i, j] = [0, 0];
  while (i < a.lines.length || j < b.lines.length) {
    if (i < a.lines.length && !removed[i] && !added[j]) {
      rows.push({ a: i++, b: j++, equal: true });
      continue;
    }
    const [from, to] = [i, j];
    while (removed[i]) i++;
    while (added[j]) j++;
    for (const [x, y] of pairs(a.lines.slice(from, i), b.lines.slice(to, j))) {
      rows.push({ a: x === undefined ? undefined : from + x, b: y === undefined ? undefined : to + y });
    }
  }
  for (const row of rows) {
    if (row.equal || row.a === undefined || row.b === undefined) continue;
    const [left, right] = [a.lines[row.a], b.lines[row.b]];
    row.marks = changedPieces(left, right, plain);
    row.unseen = unseen(left, right);
    if ((a.ended || row.a < a.lines.length - 1) !== (b.ended || row.b < b.lines.length - 1)) row.lineEnd = true;
  }
  return { before: a, after: b, rows, shortest, removed: count(removed), added: count(added) };
}
const count = (flags) => flags.filter(Boolean).length;

/**
 * Which removed line became which added line: pairs of numbers in order, with undefined where there is none. Lines
 * that look alike belong together, so that one new line above a changed one doesn't shift everything.
 */
function pairs(removed, added) {
  const [n, m] = [removed.length, added.length];
  if (n === 0 || m === 0 || n * m > 2500) return Array.from({ length: Math.max(n, m) }, (_, i) => [i < n ? i : undefined, i < m ? i : undefined]);

  const words = (line) => line.match(/[\p{L}\p{N}]+|[^\s\p{L}\p{N}]/gu) ?? [];
  const [left, right] = [removed.map(words), added.map(words)];
  const alike = left.map((x) => right.map((y) => likeness(x, y)));
  // best[i][j]: how well the lines from i and j on fit together.
  const best = Array.from({ length: n + 1 }, () => new Float64Array(m + 1));
  for (let i = n - 1; i >= 0; i--) {
    for (let j = m - 1; j >= 0; j--) best[i][j] = Math.max(best[i + 1][j], best[i][j + 1], alike[i][j] + best[i + 1][j + 1]);
  }
  const found = [];
  let [i, j] = [0, 0];
  while (i < n && j < m) {
    if (best[i][j] === alike[i][j] + best[i + 1][j + 1]) found.push([i++, j++]);
    else if (best[i][j] === best[i + 1][j]) found.push([i++, undefined]);
    else found.push([undefined, j++]);
  }
  while (i < n) found.push([i++, undefined]);
  while (j < m) found.push([undefined, j++]);
  return found;
}

/** The share of the words two lines have in common, from 0 to 1; a little above 0 so that any pair beats none. */
function likeness(x, y) {
  const left = new Map();
  for (const word of x) left.set(word, (left.get(word) ?? 0) + 1);
  let common = 0;
  for (const word of y) {
    if (left.get(word) > 0) {
      left.set(word, left.get(word) - 1);
      common++;
    }
  }
  return 0.01 + (2 * common) / (x.length + y.length || 1);
}

// A word, a piece of white space, or any other character as a person counts them: an emoji with its skin colour or
// its family stays whole. Intl.Segmenter knows that too, but keeps "09:12" and "a.b" together, and not every browser has it.
const pieces = /[\p{L}\p{N}_][\p{L}\p{N}\p{M}_‌‍]*|[ ]+|\t+|\p{RI}{2}|.[\p{M}\p{Emoji_Modifier}\u{e0020}-\u{e007f}]*(?:‍.[\p{M}\p{Emoji_Modifier}]*)*/gsu;

/** The lines cut up as [[text, changed], …] for both sides. Undefined when they share too little to point at words. */
function changedPieces(left, right, plain) {
  const [x, y] = [left.match(pieces) ?? [], right.match(pieces) ?? []];
  if (x.length + y.length > 4000) return undefined;
  const { removed, added } = diff(x.map(plain), y.map(plain));
  const letters = (list, changed) => list.filter((piece, i) => !changed[i] && piece.trim()).join("").length;
  const all = Math.max(left.replace(/\s/g, "").length, right.replace(/\s/g, "").length);
  if (all > 0 && letters(x, removed) < all * 0.25) return undefined;
  const join = (list, changed) => {
    const joined = [];
    list.forEach((piece, i) => {
      const mark = changed[i] && plain(piece) !== "";
      if (joined.at(-1)?.[1] === mark) joined.at(-1)[0] += piece;
      else joined.push([piece, mark]);
    });
    return joined;
  };
  return [join(x, removed), join(y, added)];
}

// What makes lines differ that look the same. Each takes one difference away.
const differences = {
  "regeleinden (Windows of Unix)": (line) => line.replace(/\r$/, ""),
  "harde spaties": (line) => line.replace(/[  -  　]/g, " "),
  "onzichtbare tekens": (line) => line.replace(/[­​‎‏⁠﻿]/g, ""),
  "tabs tegenover spaties": (line, other) => ((line + other).includes("\t") ? line.replace(/[ \t]+/g, " ") : line),
  "spaties aan het eind": (line) => line.replace(/[ \t]+$/, ""),
  "letters met een accent die anders zijn opgebouwd": (line) => line.normalize("NFC"),
};

/** The names of the invisible differences when there are no others, or an empty list. */
function unseen(left, right) {
  const equalWithout = (names) => {
    let [x, y] = [left, right];
    for (const name of names) [x, y] = [differences[name](x, y), differences[name](y, x)];
    return x === y;
  };
  const names = Object.keys(differences);
  if (left === right || !equalWithout(names)) return [];
  return names.filter((name) => !equalWithout(names.filter((other) => other !== name)));
}

/**
 * The difference as a unified diff, which `git apply` and `patch` read. Lines that count as equal come from the old
 * text, or the patch would not fit on it.
 */
export function patchOf({ before, after, rows }, name, context = 3) {
  // Removed before added within a group, as every diff does; the rows have them in pairs.
  const steps = [];
  for (let i = 0; i < rows.length; i++) {
    if (rows[i].equal) {
      steps.push({ sign: " ", ...rows[i] });
      continue;
    }
    const start = i;
    while (i + 1 < rows.length && !rows[i + 1].equal) i++;
    const group = rows.slice(start, i + 1);
    steps.push(...group.filter(({ a }) => a !== undefined).map(({ a }) => ({ sign: "-", a })));
    steps.push(...group.filter(({ b }) => b !== undefined).map(({ b }) => ({ sign: "+", b })));
  }
  continueLastLine(steps, before);
  if (steps.every(({ sign }) => sign === " ")) return "";

  // How many lines of each text come before a step: the line numbers of a stretch.
  let [old, fresh] = [0, 0];
  for (const step of steps) {
    [step.old, step.fresh] = [old, fresh];
    if (step.sign !== "+") old++;
    if (step.sign !== "-") fresh++;
  }

  const path = name.replace(/[\\/"\p{Cc}]/gu, "_");
  // git ends a name that has a space in it with a tab.
  const tab = path.includes(" ") ? "\t" : "";
  let patch = `diff --git a/${path} b/${path}\n--- a/${path}${tab}\n+++ b/${path}${tab}\n`;
  for (const [from, to] of hunks(steps, context)) patch += hunk(steps.slice(from, to), before, after);
  return patch;
}

/** With white space ignored, the old last line can be "equal" and still lack its line end, while lines follow. */
function continueLastLine(steps, before) {
  const last = steps.findIndex(({ a }) => a === before.lines.length - 1);
  if (before.ended || last < 0 || steps[last].sign !== " " || last === steps.length - 1) return;
  const { a, b } = steps[last];
  steps.splice(last, 1, { sign: "-", a }, { sign: "+", b });
}

/** Stretches of steps around the changes, with those that touch joined. */
function hunks(steps, context) {
  const found = [];
  steps.forEach(({ sign }, i) => {
    if (sign === " ") return;
    const [from, to] = [Math.max(0, i - context), Math.min(steps.length, i + context + 1)];
    if (found.length > 0 && from <= found.at(-1)[1]) found.at(-1)[1] = to;
    else found.push([from, to]);
  });
  return found;
}

function hunk(steps, before, after) {
  // A side without lines counts from the line before it, the other from one on; a count of one is left out.
  const range = (start, other) => {
    const length = steps.filter(({ sign }) => sign !== other).length;
    return `${length ? start + 1 : start}${length === 1 ? "" : `,${length}`}`;
  };
  const body = steps.map(({ sign, a, b }) => {
    const [text, line] = sign === "+" ? [after, b] : [before, a];
    const unfinished = !text.ended && line === text.lines.length - 1;
    return `${sign}${text.lines[line]}\n${unfinished ? "\\ No newline at end of file\n" : ""}`;
  });
  return `@@ -${range(steps[0].old, "+")} +${range(steps[0].fresh, "-")} @@\n${body.join("")}`;
}
