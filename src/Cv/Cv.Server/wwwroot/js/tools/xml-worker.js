// Reads and checks XML with libxml2, the library behind many other programs. Here and not on the page: it is a megabyte to
// load, and a document that keeps it busy for ever only hangs this worker, which the page can stop.
import { ParseOption, XmlDocument, XmlLibError, XsdValidator } from "../libxml2/index.mjs";
import { CannotDraft, draft } from "./xml-draft.js";
import { format } from "./xml-format.js";
import { againstSchema, inSchema, mistakesIn } from "./xml-messages.js";

// Entities are written out, because the validator can't see through them. Nothing is ever loaded from outside.
const option =
  ParseOption.XML_PARSE_NOENT | ParseOption.XML_PARSE_NO_XXE | ParseOption.XML_PARSE_NONET | ParseOption.XML_PARSE_BIG_LINES;
// The text is already decoded, whatever its first line says.
const read = (text) => XmlDocument.fromString(text, { encoding: "utf-8", option });

/** What `work` gives, or the list of mistakes that `say` makes of what libxml2 throws. */
function attempt(work, say) {
  try {
    return { done: work() };
  } catch (error) {
    if (error instanceof XmlLibError) return { mistakes: say(error.details) };
    throw error;
  }
}

const mostErrors = 100; // enough to keep somebody busy
const xs = { xs: "http://www.w3.org/2001/XMLSchema" };

/** { mistakes } in the schema itself, or { errors } of the document; `skipped` are the files it asks for. */
function checkAgainst(document, text) {
  const { done: source, mistakes } = attempt(() => read(text), mistakesIn);
  if (!source) return { mistakes };
  try {
    const skipped = source.find("/xs:schema/xs:import[@schemaLocation]", xs).map((node) => node.attr("schemaLocation").value);
    const newer = source.find("//xs:assert | //xs:assertion | //xs:alternative | //xs:override | //xs:openContent", xs).length > 0;
    const { done: validator, mistakes } = attempt(() => XsdValidator.fromDoc(source), inSchema);
    if (!validator) return { mistakes, skipped, newer };
    try {
      const { mistakes: errors = [] } = attempt(() => validator.validate(document), againstSchema);
      return { errors: errors.slice(0, mostErrors), count: errors.length, skipped };
    } finally {
      validator.dispose();
    }
  } finally {
    source.dispose();
  }
}

function check({ xml, xsd, indent }) {
  const { done: document, mistakes } = attempt(() => read(xml), mistakesIn);
  if (!document) return { mistakes };
  try {
    return {
      ...format(xml, indent),
      schema: xsd.trim() ? checkAgainst(document, xsd) : null,
    };
  } finally {
    document.dispose();
  }
}

/** A draft that its own example does not pass is no draft. */
function makeDraft({ xml }) {
  const { done: document } = attempt(() => read(xml), mistakesIn);
  if (!document) return { problem: "Eerst moet de XML zelf kloppen. Daarna kan ik er een schema van maken." };
  try {
    const xsd = draft(document.root);
    const { errors } = checkAgainst(document, xsd);
    return errors?.length === 0 ? { xsd } : { problem: "Van deze XML lukt het niet om een goed ontwerp te maken." };
  } catch (error) {
    if (error instanceof CannotDraft) return { problem: error.message };
    throw error;
  } finally {
    document.dispose();
  }
}

onmessage = ({ data }) => postMessage(data.draft ? makeDraft(data) : check(data));

// The page waits with its first question until everything is loaded.
postMessage({ ready: true });
