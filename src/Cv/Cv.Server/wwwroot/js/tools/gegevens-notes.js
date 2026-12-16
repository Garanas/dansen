// What a conversion wants to tell: one sentence for every kind of thing, however often it happens.
const shorten = (text, length = 40) => (text.length > length ? `${text.slice(0, length)}…` : text);

export class Notes {
  #found = new Map();

  /** A sentence, or a function that makes one from the examples seen ("a, b en nog 4"). */
  add(sentence, example = "", key = sentence) {
    const found = this.#found.get(key) ?? { sentence, examples: new Set() };
    found.examples.add(example);
    this.#found.set(key, found);
  }

  get texts() {
    return [...this.#found.values()].map(({ sentence, examples }) => {
      if (typeof sentence === "string") return sentence;
      const some = [...examples].slice(0, 3).map((example) => shorten(String(example)));
      if (examples.size > 3) some.push(`nog ${examples.size - 3}`);
      const last = some.pop();
      return sentence(some.length ? `${some.join(", ")} en ${last}` : last, examples.size);
    });
  }
}

/** Something wrong in what was typed. With `at`, the index in the text, the page can show the place. */
export class Mistake extends Error {
  constructor(message, at) {
    super(message);
    this.at = at;
  }
}
