// Reads a pattern just far enough to say in Dutch what is wrong with it, and what its groups are called.

export const flagMeanings = {
  g: "alle treffers, niet alleen de eerste",
  i: "hoofdletters en kleine letters zijn gelijk",
  m: "^ en $ gelden voor elke regel",
  s: "de punt past ook op een nieuwe regel",
  u: "een emoji telt als één teken",
  v: "zoals u, met meer mogelijkheden tussen [ ]",
  y: "een treffer moet meteen aansluiten",
  d: "onthoudt ook waar groepen staan; hier zie je geen verschil",
};

/** What is wrong with the flags, or null. */
export function flagMistake(flags) {
  for (const flag of flags) {
    if (!(flag in flagMeanings))
      return `De optie “${flag}” bestaat niet. Je kunt kiezen uit ${Object.keys(flagMeanings).join(", ")}.`;
    if (flags.indexOf(flag) !== flags.lastIndexOf(flag)) return `De optie “${flag}” staat er twee keer.`;
  }
  return flags.includes("u") && flags.includes("v") ? "De opties u en v gaan niet samen. Kies er een." : null;
}

/** The brackets and the rest of the pattern, without what is escaped or inside [ ]. */
function* outsideClasses(pattern) {
  let open = -1;
  for (let i = 0; i < pattern.length; i++) {
    const char = pattern[i];
    if (char === "\\") {
      if (i === pattern.length - 1) yield { char: "lone \\", at: i };
      i++;
    } else if (open >= 0) {
      if (char === "]") open = -1;
    } else if (char === "[") open = i;
    else yield { char, at: i };
  }
  if (open >= 0) yield { char: "open [", at: open };
}

/** Why the browser refuses this pattern. What it says itself is English and differs per browser. */
export function patternMistake(pattern, browserSays) {
  const open = [];
  for (const { char, at } of outsideClasses(pattern)) {
    if (char === "lone \\")
      return "De \\ aan het eind hoort bij een teken dat er nog niet staat. Zoek je een echte \\, schrijf dan \\\\.";
    if (char === "open [")
      return `De [ op plek ${at + 1} wordt nergens gesloten. Zet er een ] achter, of schrijf \\[ als je een echt haakje zoekt.`;
    if (char === "(") open.push(at);
    if (char === ")" && open.pop() === undefined)
      return `De ) op plek ${at + 1} sluit niets. Er ontbreekt een (, of schrijf \\) als je een echt haakje zoekt.`;
    if ("*+?".includes(char) && (at === 0 || (pattern[at - 1] === "|" && pattern[at - 2] !== "\\")))
      return `De ${char} op plek ${at + 1} zegt hoe vaak iets mag, maar er staat niets voor.`;
  }
  if (open.length > 0)
    return `De ( op plek ${open.at(-1) + 1} wordt nergens gesloten. Zet er een ) achter, of schrijf \\( als je een echt haakje zoekt.`;
  if (/nothing to repeat/i.test(browserSays))
    return "Ergens staat een *, +, ? of { } zonder iets ervoor om te herhalen. Twee achter elkaar mag ook niet.";
  if (/out of order|invalid range/i.test(browserSays))
    return "Een bereik staat achterstevoren. Schrijf [a-z] en {2,4}, dus de laagste eerst.";
  return `Deze expressie klopt niet. Je browser zegt: ${browserSays}`;
}

/** The name of every group in order, null for a group without one. */
export function groupNames(pattern) {
  const names = [];
  for (const { char, at } of outsideClasses(pattern)) {
    if (char !== "(") continue;
    const rest = pattern.slice(at + 1);
    const name = /^\?<([^=!>][^>]*)>/.exec(rest)?.[1];
    if (name || rest[0] !== "?") names.push(name ?? null);
  }
  return names;
}
