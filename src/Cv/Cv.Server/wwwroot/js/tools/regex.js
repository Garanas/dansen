import { $, $$, dutch, put, run, value } from "../tool.js";
import { Matcher } from "./regex-matcher.js";
import { flagMeanings, flagMistake, groupNames, patternMistake } from "./regex-pattern.js";
import { walk, walks } from "./regex-steps.js";

const mostListed = 20;

function element(tag, className = "", ...content) {
  const made = document.createElement(tag);
  made.className = className;
  made.append(...content);
  return made;
}

/** What is wrong with this expression, or null. Reading a pattern is quick; only searching with it can hang. */
function mistakeIn(pattern, flags) {
  const wrong = flagMistake(flags);
  if (wrong) return wrong;
  try {
    new RegExp(pattern, flags);
    return null;
  } catch (error) {
    return patternMistake(pattern, error.message);
  }
}

const tooSlow =
  "Na een seconde zoeken gestopt. Dit patroon laat de computer te veel mogelijkheden proberen. Zoek naar een herhaling in een herhaling, zoals (a+)+.";

/** Why there is no result, or null when there is one. */
function troubleWith(answer) {
  if (answer.timedOut) return tooSlow;
  return answer.failed ? "Het zoeken lukte niet. Herlaad de pagina en probeer het nog eens." : null;
}

// ---------- The tool ----------
const matcher = new Matcher();

async function search() {
  const pattern = value("pattern");
  const flags = value("flags").trim();
  const text = value("text");
  $("#flag-meanings").replaceChildren(
    ...[...new Set(flags)]
      .filter((flag) => flag in flagMeanings)
      .map((flag) => element("li", "", element("code", "", flag), ` ${flagMeanings[flag]}`)),
  );

  const mistake = pattern ? mistakeIn(pattern, flags) : null;
  // Also when there is nothing to search: an answer still on its way would overwrite this one.
  const answer = await matcher.find(mistake ? "(?!)" : pattern || "(?!)", mistake ? "" : flags, text);
  if (!answer) return;

  const trouble = mistake ?? troubleWith(answer);
  put("error", trouble ?? "");
  $("#error").hidden = !trouble;
  const { matches = [], total = 0 } = answer;
  mark($("#marked"), text, matches);
  put("count", trouble ? "" : pattern ? counted(total, matches.length) : "Typ een expressie om te zoeken.");
  list(matches, total, groupNames(pattern));
}
run(search);

function counted(total, marked) {
  if (total === 0) return "Geen treffers";
  const count = `${dutch(total)} ${total === 1 ? "treffer" : "treffers"}`;
  return total > marked ? `${count}, waarvan de eerste ${dutch(marked)} gekleurd` : count;
}

/** The text with every match marked. A match of nothing, as a* finds between letters, gets a thin line. */
function mark(target, text, matches) {
  const pieces = [];
  let at = 0;
  for (const match of matches) {
    pieces.push(text.slice(at, match.index), element("mark", match.text ? "" : "nothing", match.text));
    at = match.index + match.text.length;
  }
  target.replaceChildren(...pieces, text.slice(at));
}

function list(matches, total, names) {
  const items = matches.slice(0, mostListed).map((match) => {
    const item = element("li", "", element("b", "mono", match.text || "lege treffer"));
    if (match.groups.length > 0) {
      const groups = match.groups.flatMap((group, i) => [
        element("dt", "", names[i] ? `${i + 1}, ${names[i]}` : `groep ${i + 1}`),
        element("dd", group ? "" : "faint", group ?? "deed niet mee"),
      ]);
      groups.filter((part) => !part.textContent).forEach((part) => (part.textContent = "leeg"));
      item.append(element("dl", "facts-list", ...groups));
    }
    return item;
  });
  if (total > items.length && items.length > 0) items.push(element("li", "more faint", `en nog ${dutch(total - items.length)}`));
  $("#matches").replaceChildren(...items);
}

// ---------- The walk along the text ----------
let shown = walks.postcode;
let steps = walk(shown);
let step = -1;

const signs = { yes: "✓", no: "✗", back: "↩" };

function showStep() {
  const now = steps[step];
  $("#walk-pattern").replaceChildren(
    ...shown.tokens.map((token, i) => element("span", i === (now?.token ?? 0) ? "current" : "", token.source)),
  );
  $("#walk-text").replaceChildren(
    ...[...shown.text].map((char, i) => {
      const cell = element("span", "", char);
      if (now && i >= now.start && i < now.end) cell.classList.add("taken");
      if (i === now?.look) {
        cell.classList.add("current");
        cell.dataset.sign = signs[now.sign];
      }
      return cell;
    }),
  );
  put("walk-words", now?.words ?? "De speurder staat klaar voor het eerste teken.");
  put("walk-count", `Stap ${step + 1} van ${steps.length}`);
  $("#walk-back").disabled = step < 0;
  $("#walk-next").disabled = $("#walk-end").disabled = step === steps.length - 1;
}

function go(to) {
  step = to;
  showStep();
}
$("#walk-next").addEventListener("click", () => go(step + 1));
$("#walk-back").addEventListener("click", () => go(step - 1));
$("#walk-end").addEventListener("click", () => go(steps.length - 1));
const walkPicks = $$("button[data-walk]");
for (const pick of walkPicks) {
  pick.addEventListener("click", () => {
    walkPicks.forEach((other) => other.setAttribute("aria-pressed", other === pick));
    shown = walks[pick.dataset.walk];
    steps = walk(shown);
    go(-1);
  });
}
$$("[data-walk-controls]").forEach((controls) => (controls.hidden = false));
showStep();

// ---------- The detective who never gives up ----------
const mostDivisions = 16;

/** The queue split up: between every two people there is a gap or not, so each bit of the number is a gap. */
const division = (people, number) =>
  Array.from({ length: people }, (_, i) => (i > 0 && (number >> (i - 1)) & 1 ? " a" : "a"))
    .join("")
    .split(" ");

function queue() {
  const people = Number(value("queue"));
  const ways = 2 ** (people - 1);
  put("queue-count", String(people));
  put("queue-ways", dutch(ways));
  put("queue-unit", ways === 1 ? "manier om groepjes te maken" : "manieren om groepjes te maken");
  put("queue-time", `Bij honderd miljoen per seconde ${duration(ways / 1e8)}.`);
  // A long queue does not fit the picture, and the number has made the point by then.
  const drawn = people > 10 ? 0 : Math.min(ways, mostDivisions);
  const rows = Array.from({ length: drawn }, (_, i) =>
    element("span", "", ...division(people, i).map((group) => element("i", "", group))),
  );
  if (drawn && ways > drawn) rows.push(element("span", "faint", `en nog ${dutch(ways - drawn)}`));
  $("#queue-groups").replaceChildren(...rows);
}

function duration(seconds) {
  if (seconds < 0.1) return "merk je daar niets van";
  if (seconds < 1) return "is dat minder dan een seconde";
  if (seconds < 90) return `is dat ${dutch(Math.round(seconds))} ${Math.round(seconds) === 1 ? "seconde" : "seconden"}`;
  if (seconds < 5400) return `is dat ${dutch(Math.round(seconds / 60))} minuten`;
  return `is dat ${dutch(seconds / 3600, { maximumFractionDigits: 1 })} uur`;
}

$("#queue").addEventListener("input", queue);
$("#queue-try").hidden = false;
$("#queue-try button").addEventListener("click", () => {
  $("#pattern").value = "(a+)+b";
  $("#flags").value = "g";
  $("#text").value = `${"a".repeat(Number(value("queue")))}!`;
  search();
  $("#tool").scrollIntoView({ block: "center" });
  $("#pattern").focus({ preventScroll: true });
});
queue();

// ---------- Challenges ----------
const challenges = $$(".challenge");
const challengePicks = challenges.map((challenge, i) => {
  const text = $(".challenge-text", challenge).textContent;
  const solution = $(".challenge-solution code", challenge).textContent;
  const wanted = [...text.matchAll(new RegExp(solution, "g"))].map((match) => ({ index: match.index, text: match[0] }));
  const own = new Matcher();
  const input = $("input", challenge);
  const verdict = $(".challenge-verdict", challenge);
  const pick = element("button", "btn compact", challenge.dataset.name);
  pick.type = "button";
  pick.addEventListener("click", () => showChallenge(i));

  async function check() {
    const mistake = input.value ? mistakeIn(input.value, "g") : null;
    const answer = await own.find(mistake ? "(?!)" : input.value || "(?!)", "g", text);
    if (!answer) return;
    const { matches = [] } = answer;
    mark($(".challenge-text", challenge), text, matches);
    const trouble = mistake ?? troubleWith(answer);
    const solved = !trouble && same(matches, wanted);
    verdict.hidden = !input.value;
    verdict.classList.toggle("ok", solved);
    verdict.textContent =
      trouble ?? (solved ? `✓ Goed gespeurd. Je hebt ze alle ${wanted.length}.` : stillWrong(matches, wanted));
    // Once solved it stays solved, also when you go on trying.
    if (solved) pick.textContent = `✓ ${challenge.dataset.name}`;
  }
  input.addEventListener("input", check);

  const solutionButton = $(".challenge-show", challenge);
  $("button", solutionButton).addEventListener("click", () => {
    solutionButton.hidden = true;
    $(".challenge-solution", challenge).hidden = false;
  });
  solutionButton.hidden = $(".challenge-try", challenge).hidden = false;
  $(".challenge-solution", challenge).hidden = true;
  return pick;
});

const isIn = (list, match) => list.some((other) => other.index === match.index && other.text === match.text);
const same = (matches, wanted) => matches.length === wanted.length && wanted.every((match) => isIn(matches, match));

function stillWrong(matches, wanted) {
  const extra = matches.find((match) => !isIn(wanted, match));
  if (extra)
    return extra.text
      ? `Nog niet: je vindt ook “${extra.text}”, en die was niet gevraagd.`
      : "Nog niet: je patroon past ook op niets, en dat vind je overal.";
  if (matches.length === 0) return "Nog geen treffers.";
  return `Je hebt er ${matches.length} van de ${wanted.length}. “${wanted.find((match) => !isIn(matches, match)).text}” mis je nog.`;
}

function showChallenge(number) {
  challenges.forEach((challenge, i) => (challenge.hidden = i !== number));
  challengePicks.forEach((pick, i) => pick.setAttribute("aria-pressed", i === number));
}
$("#challenge-picks").append(...challengePicks);
$("#challenge-picks").hidden = false;
showChallenge(0);
