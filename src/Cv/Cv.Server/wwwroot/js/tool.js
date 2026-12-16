// What the tools share. A tool is a module in js/tools/ that imports this.
export const $ = (selector, root = document) => root.querySelector(selector);
export const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];

// The fields of the form, by id.
export const value = (id) => document.getElementById(id).value;
export const checked = (id) => document.getElementById(id).checked;
export const put = (id, text) => {
  document.getElementById(id).textContent = text;
};
/** A whole number from a field, kept between min and max; min when it holds no number. */
export const wholeNumber = (id, min, max) => Math.min(max, Math.max(min, Math.floor(Number(value(id))) || min));

/** Runs the tool now and after every change in its form. The event is passed along; at the start there is none. */
export function run(calculate) {
  const form = $("#tool");
  form.addEventListener("submit", (event) => event.preventDefault());
  form.addEventListener("input", calculate);
  // "Maak nieuwe": a button with data-run.
  $$("[data-run]", form).forEach((button) => button.addEventListener("click", () => calculate()));
  calculate();
}

/** For text that goes into innerHTML. */
export const escapeHtml = (text) =>
  String(text ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);

export const hex = (bytes) => [...bytes].map((byte) => byte.toString(16).padStart(2, "0")).join("");
export const dutch = (number, options) => number.toLocaleString("nl-NL", options);

/** A random whole number below max, every one equally likely. */
export function randomBelow(max) {
  const draw = new Uint32Array(1);
  const limit = Math.floor(2 ** 32 / max) * max;
  do crypto.getRandomValues(draw);
  while (draw[0] >= limit);
  return draw[0] % max;
}

// Text as Base64, through UTF-8; reading throws on what is no Base64 or no text. Base64url is read as well.
export const toBase64 = (text) => btoa(Array.from(new TextEncoder().encode(text), (byte) => String.fromCharCode(byte)).join(""));
export const toBase64Url = (text) => toBase64(text).replaceAll("+", "-").replaceAll("/", "_").replace(/=+$/, "");
export const fromBase64 = (text) =>
  new TextDecoder("utf-8", { fatal: true }).decode(
    Uint8Array.from(atob(text.trim().replaceAll("-", "+").replaceAll("_", "/")), (c) => c.charCodeAt(0)),
  );

export function download(name, blob) {
  const link = document.createElement("a");
  link.href = URL.createObjectURL(blob);
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}

// An Anatomy (Components/Story/Anatomy.razor): one part of the example at a time.
for (const anatomy of $$("[data-anatomy]")) {
  const pick = (key) => {
    $$("[data-pick]", anatomy).forEach((button) => button.setAttribute("aria-pressed", button.dataset.pick === key));
    $$("[data-part]", anatomy).forEach((part) => part.classList.toggle("picked", part.dataset.part === key));
    $$("[data-explains]", anatomy).forEach((text) => (text.hidden = text.dataset.explains !== key));
  };
  anatomy.classList.add("live");
  anatomy.addEventListener("click", (event) => {
    const target = event.target.closest("[data-pick], [data-part]");
    if (target) pick(target.dataset.pick ?? target.dataset.part);
  });
  pick($("[data-pick]", anatomy).dataset.pick);
}
