// How a regex engine walks over a text, as a list of steps to look at. A real engine does the same, only faster.
// It knows just enough for the examples of the story: a row of tokens, each with how often it may occur.

const digit = { source: "\\d", wants: "een cijfer", fits: (c) => /\d/.test(c) };
const space = { source: "\\s", wants: "een spatie", fine: "Een spatie, en die mag hier.", fits: (c) => /\s/.test(c) };
const capital = { source: "[A-Z]", wants: "een hoofdletter", fits: (c) => /[A-Z]/.test(c) };
const quote = {
  source: '"',
  wants: "een aanhalingsteken",
  fine: "Een aanhalingsteken. Precies wat hij zocht.",
  fits: (c) => c === '"',
};
const any = { source: ".", wants: "een teken", fine: "De punt vindt elk teken goed, dus dit ook.", fits: () => true };
const times = (token, min, max, howOften = "", lazy = false) => ({ ...token, min, max, lazy, source: token.source + howOften });

export const walks = {
  postcode: {
    text: "Lijn 2, 3511 AB",
    tokens: [times(digit, 4, 4, "{4}"), times(space, 0, 1, "?"), times(capital, 2, 2, "{2}")],
  },
  greedy: { text: '"ja" of "nee"!', tokens: [times(quote, 1, 1), times(any, 1, Infinity, "+"), times(quote, 1, 1)] },
  lazy: { text: '"ja" of "nee"!', tokens: [times(quote, 1, 1), times(any, 1, Infinity, "+?", true), times(quote, 1, 1)] },
};

/** A step: { token, start, end, look, sign, words }. From start to end is taken; look is the character looked at. */
export function walk({ text, tokens }) {
  const steps = [];
  const names = { " ": "de spatie", '"': "het aanhalingsteken" };
  const show = (char) => names[char] ?? `“${char}”`;
  const sentence = (words) => words[0].toUpperCase() + words.slice(1);

  function from(start) {
    const add = (token, end, look, sign, words) => steps.push({ token, start, end, look, sign, words });

    /** The end of the match when the tokens from this one on fit here, or -1. */
    function match(index, at) {
      if (index === tokens.length) return at;
      const token = tokens[index];
      const next = tokens[index + 1];
      let count = 0;

      const take = () => {
        if (at >= text.length) {
          add(index, at, at, "no", `De tekst is op, en hier moet nog ${token.wants} komen.`);
          return false;
        }
        const fits = token.fits(text[at]);
        if (fits) {
          count++;
          at++;
          const counted = token.min > 1 ? ` Dat is nummer ${count} van ${token.min}.` : "";
          add(index, at, at - 1, "yes", token.fine ?? `${show(text[at - 1])} is ${token.wants}.${counted}`);
        } else {
          const still = count >= token.min;
          const then = still ? `Dat mag, want ${token.wants} hoefde hier niet. Door met ${next.source}.` : "";
          add(index, at, at, "no", sentence(`${show(text[at])} is ${token.wants.replace("een", "geen")}. ${then}`).trim());
        }
        return fits;
      };

      const until = token.lazy ? token.min : token.max;
      while (count < until && (count < token.min || at < text.length)) if (!take()) break;
      if (count < token.min) return -1;

      for (;;) {
        const end = match(index + 1, at);
        if (end >= 0) return end;
        if (token.lazy) {
          if (count >= token.max || !take()) return -1;
        } else {
          if (count <= token.min) return -1;
          count--;
          at--;
          add(index, at, at, "back", `Te veel gepakt. Hij geeft ${show(text[at])} terug en kijkt of ${next.source} nu past.`);
        }
      }
    }

    const end = match(0, start);
    if (end >= 0) add(-1, end, -1, "found", `Alles past. Gevonden: ${text.slice(start, end)}`);
    else if (start < text.length) steps.at(-1).words += " Dus opnieuw, één teken verder.";
    return end >= 0;
  }

  for (let start = 0; start < text.length; start++) if (from(start)) break;
  return steps;
}
