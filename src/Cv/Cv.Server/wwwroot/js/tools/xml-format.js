// Makes XML readable without touching what it means. It works on the text itself, so quotes, entities, CDATA and the
// declaration stay as they were written. Only for XML that the parser has already found well-formed.

const doctype = /<!DOCTYPE(?:"[^"]*"|'[^']*'|\[(?:"[^"]*"|'[^']*'|<!--[\s\S]*?-->|<\?[\s\S]*?\?>|[^\]"'<]+|<)*\]|[^[>"']+)*>/y;
const token = /<!--[\s\S]*?-->|<!\[CDATA\[[\s\S]*?\]\]>|<\?[\s\S]*?\?>|<(?:"[^"]*"|'[^']*'|[^'">]+)*>|[^<]+/y;
const blank = /^[ \t\r\n]*$/;

/** The text as a tree: { open, close, children, start, end } for an element, { text } for everything else. */
function read(source) {
  const root = { children: [] };
  const path = [root];
  let at = 0;
  while (at < source.length) {
    const pattern = source.startsWith("<!DOCTYPE", at) ? doctype : token;
    pattern.lastIndex = at;
    const text = pattern.exec(source)?.[0];
    if (!text) throw new Error(`No XML at ${at}`);
    const start = at;
    at += text.length;
    const parent = path.at(-1);
    if (!text.startsWith("<") || /^<[!?]/.test(text)) parent.children.push({ text });
    else if (text.startsWith("</")) {
      parent.close = text;
      parent.end = at;
      path.pop();
    } else {
      const element = { open: text, children: [], start, end: at };
      parent.children.push(element);
      if (!text.endsWith("/>")) path.push(element);
    }
  }
  return root.children;
}

// Between the attributes one space is enough; inside the quotes everything counts.
const tidy = (tag) =>
  tag
    .replace(/"[^"]*"|'[^']*'|\s+/g, (part) => (/^\s/.test(part) ? " " : part))
    .replace(/ ?(\/?>)$/, "$1");

/**
 * { text, mixed, kept }: `mixed` are the elements with text and tags in between each other, `kept` those that ask for it
 * with xml:space. Both are left exactly as they were; each is { name, line }.
 */
export function format(source, indent) {
  const result = [];
  const [mixed, kept] = [[], []];
  const newLine = indent ? "\n" : "";
  const about = (element) => ({
    name: /^<([^\s/>]+)/.exec(element.open)[1],
    line: source.slice(0, element.start).split("\n").length,
  });

  function write(element, margin) {
    const { open, close, children } = element;
    const elements = children.some((child) => child.open);
    const text = children.some((child) => !child.open && !/^<(!--|\?)/.test(child.text) && !blank.test(child.text));
    const space = /\sxml:space\s*=\s*["']preserve["']/.test(open);
    // Spaces around a tag in running text are part of the text. Without an element inside there is nothing to indent.
    if (text || space || !elements) {
      if (space) kept.push(element);
      else if (text && elements) mixed.push(element);
      const asIs = space || (text && elements);
      result.push(asIs ? source.slice(element.start, element.end) : tidy(open) + children.map((child) => child.text).join("") + (close ? tidy(close) : ""));
      return;
    }
    result.push(tidy(open));
    for (const child of children) {
      if (!child.open && blank.test(child.text)) continue;
      result.push(newLine, margin + indent);
      if (child.open) write(child, margin + indent);
      else result.push(child.text);
    }
    result.push(newLine, margin, tidy(close));
  }

  for (const part of read(source)) {
    if (!part.open && blank.test(part.text)) continue;
    if (result.length) result.push(newLine);
    if (part.open) write(part, "");
    else result.push(part.text);
  }
  const some = (elements) => ({ count: elements.length, first: elements[0] && about(elements[0]) });
  return { text: result.join(""), mixed: some(mixed), kept: some(kept) };
}
