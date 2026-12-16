// Drafts an XSD from one example: the order, how often something occurs and what kind of value it is. What the example
// does not show it cannot know, so the page calls it a draft.

const isDate = (text) => /^\d{4}-\d\d-\d\d$/.test(text) && !Number.isNaN(Date.parse(text)) && new Date(text).toISOString().startsWith(text);
const kinds = {
  integer: (text) => /^-?(0|[1-9]\d{0,14})$/.test(text),
  decimal: (text) => /^-?(0|[1-9]\d{0,14})(\.\d+)?$/.test(text),
  boolean: (text) => /^(true|false)$/.test(text),
  date: isDate,
  dateTime: (text) => isDate(text.slice(0, 10)) && /^.{10}T([01]\d|2[0-3]):[0-5]\d:[0-5]\d(\.\d+)?(Z|[+-](0\d|1[0-3]):[0-5]\d)?$/.test(text),
};

class Values {
  kinds = Object.keys(kinds);
  add(text) {
    this.kinds = this.kinds.filter((kind) => kinds[kind](text.trim()));
  }
  get type() {
    return `xs:${this.kinds[0] ?? "string"}`;
  }
}

export class CannotDraft extends Error {}

const instance = "http://www.w3.org/2001/XMLSchema-instance";

/** What all elements on the same path have in common. */
class Model {
  seen = 0;
  text = false;
  mixed = false;
  shuffled = false; // the same name twice with another in between
  values = new Values();
  attributes = new Map();
  children = new Map();
  after = new Map(); // name → the names that were seen right before it

  add(element, space) {
    if (element.namespaceUri !== space) throw new CannotDraft("Deze XML gebruikt meer dan één namespace. Daar horen meer schema’s bij, en dat lukt hier niet.");
    for (const attribute of element.attrs) {
      if (attribute.namespaceUri === instance && attribute.name === "nil") this.nillable = true;
      else if (attribute.namespaceUri === instance && attribute.name !== "type") continue;
      else if (attribute.namespaceUri)
        throw new CannotDraft(`Het attribuut ${attribute.prefix ?? attribute.namespacePrefix}:${attribute.name} hoort bij een ander schema. Daar kan ik geen ontwerp voor maken.`);
      else {
        const known = this.attributes.get(attribute.name) ?? { seen: 0, values: new Values() };
        known.seen++;
        known.values.add(attribute.value);
        this.attributes.set(attribute.name, known);
      }
    }
    const inside = element.find("*");
    const text = element.find("text()").map((node) => node.content).join("");
    if (inside.length) this.mixed ||= text.trim() !== "";
    else if (text) this.text = true;
    if (!inside.length) this.values.add(text);

    const counts = new Map();
    let previous;
    for (const child of inside) {
      const { name } = child;
      if (name !== previous) {
        if (counts.has(name)) this.shuffled = true;
        if (!this.after.has(name)) this.after.set(name, new Set());
        if (previous !== undefined) this.after.get(name).add(previous);
      }
      previous = name;
      counts.set(name, (counts.get(name) ?? 0) + 1);
      if (!this.children.has(name)) this.children.set(name, { model: new Model(), least: this.seen ? 0 : Infinity, most: 0 });
      this.children.get(name).model.add(child, space);
    }
    for (const [name, child] of this.children) {
      child.least = Math.min(child.least, counts.get(name) ?? 0);
      child.most = Math.max(child.most, counts.get(name) ?? 0);
    }
    this.seen++;
  }

  /** The names in an order that fits every example, or null when there is none. */
  get order() {
    const left = new Map([...this.after].map(([name, before]) => [name, new Set(before)]));
    const order = [];
    while (left.size) {
      const next = [...left].find(([, before]) => before.size === 0)?.[0];
      if (next === undefined) return null;
      order.push(next);
      left.delete(next);
      for (const before of left.values()) before.delete(next);
    }
    return order;
  }

  write(name, occurs, margin, lines) {
    const start = `${margin}<xs:element name="${name}"`;
    const rest = `${this.nillable ? ' nillable="true"' : ""}${occurs}`;
    if (!this.children.size && !this.attributes.size) {
      lines.push(`${start} type="${this.values.type}"${rest}/>`);
      return;
    }
    lines.push(`${start}${rest}>`);
    const inner = `${margin}    `;
    const attributes = (margin) =>
      [...this.attributes].map(
        ([name, { seen, values }]) => `${margin}<xs:attribute name="${name}" type="${values.type}"${seen === this.seen ? ' use="required"' : ""}/>`,
      );
    lines.push(`${margin}  <xs:complexType${this.mixed || (this.text && this.children.size) ? ' mixed="true"' : ""}>`);
    if (this.children.size) {
      const order = this.shuffled || this.mixed ? null : this.order;
      lines.push(order ? `${inner}<xs:sequence>` : `${inner}<xs:choice minOccurs="0" maxOccurs="unbounded">`);
      for (const child of order ?? this.children.keys()) {
        const { model, least, most } = this.children.get(child);
        const occurs = order ? `${least === 0 ? ' minOccurs="0"' : ""}${most > 1 ? ' maxOccurs="unbounded"' : ""}` : "";
        model.write(child, occurs, `${inner}  `, lines);
      }
      lines.push(`${inner}</xs:${order ? "sequence" : "choice"}>`, ...attributes(inner));
    } else if (this.text) {
      lines.push(`${inner}<xs:simpleContent>`, `${inner}  <xs:extension base="${this.values.type}">`);
      lines.push(...attributes(`${inner}    `), `${inner}  </xs:extension>`, `${inner}</xs:simpleContent>`);
    } else lines.push(...attributes(inner));
    lines.push(`${margin}  </xs:complexType>`, `${margin}</xs:element>`);
  }
}

/** The text of the XSD for the document with this root. */
export function draft(root) {
  const space = root.namespaceUri;
  const model = new Model();
  model.add(root, space);
  const address = space.replaceAll("&", "&amp;").replaceAll('"', "&quot;").replaceAll("<", "&lt;");
  const lines = [
    '<?xml version="1.0" encoding="UTF-8"?>',
    "<!-- Ontwerp, gemaakt van één voorbeeld. Kijk elke regel na: wat is verplicht, hoe vaak mag iets, welke waarden mogen? -->",
    `<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema"${space ? ` targetNamespace="${address}"` : ""} elementFormDefault="qualified">`,
  ];
  model.write(root.name, "", "  ", lines);
  lines.push("</xs:schema>");
  return lines.join("\n");
}
