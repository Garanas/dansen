import { $, $$, dutch, put, run, value } from "../tool.js";

// A colour is [red, green, blue], each a whole number from 0 to 255.
const toHex = (colour) => `#${colour.map((part) => part.toString(16).padStart(2, "0")).join("")}`;
const fromHex = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));

/** Reads #2b5fae, 2b5fae, #25a, rgb(43 95 174) and hsl(216 60% 43%), with or without commas; null for anything else. */
function readColour(text) {
  const clean = text.trim().toLowerCase();
  const digits = clean.replace(/^#/, "");
  if (/^[\da-f]{3}$/.test(digits)) return fromHex(`#${digits.replace(/./g, "$&$&")}`);
  if (/^[\da-f]{6}$/.test(digits)) return fromHex(`#${digits}`);

  const [, name, inside] = clean.match(/^(rgb|hsl)\(([^()]*)\)$/) ?? [];
  if (!name) return null;
  const parts = inside.trim().split(/\s*,\s*|\s+/);
  const shapes = name === "rgb" ? [/^\d+$/, /^\d+$/, /^\d+$/] : [/^\d+(\.\d+)?(deg)?$/, /^\d+(\.\d+)?%$/, /^\d+(\.\d+)?%$/];
  if (parts.length !== 3 || !parts.every((part, i) => shapes[i].test(part))) return null;
  const [a, b, c] = parts.map(parseFloat);
  if (name === "rgb") return Math.max(a, b, c) <= 255 ? [a, b, c] : null;
  return b <= 100 && c <= 100 ? fromHsl(a % 360, b / 100, c / 100) : null;
}

function fromHsl(hue, saturation, lightness) {
  const reach = saturation * Math.min(lightness, 1 - lightness);
  return [0, 8, 4].map((n) => {
    const k = (n + hue / 30) % 12;
    return Math.round(255 * (lightness - reach * Math.max(-1, Math.min(k - 3, 9 - k, 1))));
  });
}

function hslText(colour) {
  const [red, green, blue] = colour.map((part) => part / 255);
  const most = Math.max(red, green, blue);
  const spread = most - Math.min(red, green, blue);
  const lightness = most - spread / 2;
  const saturation = spread === 0 ? 0 : spread / (1 - Math.abs(2 * lightness - 1));
  let hue = 0;
  if (spread > 0) {
    if (most === red) hue = ((green - blue) / spread + 6) % 6;
    else if (most === green) hue = (blue - red) / spread + 2;
    else hue = (red - green) / spread + 4;
  }
  return `hsl(${Math.round(hue * 60) % 360} ${Math.round(saturation * 100)}% ${Math.round(lightness * 100)}%)`;
}

// Between the number in a colour and the light it gives is a curve (sRGB). WCAG adds up the light.
const toLight = (part) => (part / 255 <= 0.04045 ? part / 255 / 12.92 : ((part / 255 + 0.055) / 1.055) ** 2.4);
const fromLight = (light) => Math.round(255 * (light <= 0.0031308 ? 12.92 * light : 1.055 * light ** (1 / 2.4) - 0.055));
function luminance(colour) {
  const [red, green, blue] = colour.map(toLight);
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
}

/** The contrast of WCAG 2, rounded down: 4,499 is not 4,5. */
function contrast(one, other) {
  const [dark, light] = [luminance(one), luminance(other)].sort((a, b) => a - b);
  return Math.floor(((light + 0.05) / (dark + 0.05)) * 100) / 100;
}

function verdict(ratio) {
  if (ratio >= 7) return "Ook genoeg voor de strenge norm (AAA).";
  if (ratio >= 4.5) return "Genoeg voor gewone tekst (AA).";
  if (ratio >= 3) return "Alleen genoeg voor grote tekst en knoppen.";
  return "Te weinig contrast.";
}

// ---------- The tool ----------
const names = { text: "Tekst", background: "Achtergrond" };
let background;

run((event) => {
  const picker = event?.target.id.match(/^(.+)-picker$/);
  if (picker) $(`#${picker[1]}`).value = event.target.value;

  const colours = Object.keys(names).map((id) => readColour(value(id)));
  const wrong = Object.keys(names).filter((_, i) => !colours[i]);
  const valid = wrong.length === 0;
  put(
    "problem",
    valid
      ? ""
      : `${wrong.map((id) => names[id]).join(" en ")}: dit is geen kleur die ik ken. Schrijf bijvoorbeeld #2b5fae of rgb(43 95 174).`,
  );
  Object.keys(names).forEach((id, i) => {
    $(`#${id}`).setAttribute("aria-invalid", !colours[i]);
    if (colours[i]) $(`#${id}-picker`).value = toHex(colours[i]);
  });
  $("#outcome").hidden = !valid;
  if (!valid) return;

  Object.keys(names).forEach((id, i) => {
    put(`${id}-hex`, toHex(colours[i]));
    put(`${id}-rgb`, `rgb(${colours[i].join(" ")})`);
    put(`${id}-hsl`, hslText(colours[i]));
  });

  const ratio = contrast(...colours);
  $("#preview").style.color = toHex(colours[0]);
  $("#preview").style.background = toHex(colours[1]);
  put("ratio", `${dutch(ratio)} : 1`);
  put("verdict", verdict(ratio));
  for (const norm of $$("#norms [data-needs]")) norm.dataset.met = ratio >= Number(norm.dataset.needs);

  if (String(background) !== String(colours[1])) {
    background = colours[1];
    mix(background);
  }
});

$("#swap").addEventListener("click", () => {
  const [text, back] = [value("text"), value("background")];
  $("#text").value = back;
  $("#background").value = text;
  $("#text").dispatchEvent(new Event("input", { bubbles: true }));
});

// ---------- Three torches, and the code they make ----------
function mix(colour) {
  ["red", "green", "blue"].forEach((torch, i) => {
    const stand = colour[i];
    $(`#torch-${torch}`).value = stand;
    put(`stand-${torch}`, stand);
    const alone = [0, 0, 0];
    alone[i] = stand;
    $("#dark-room").style.setProperty(`--${torch}`, toHex(alone));

    const code = stand.toString(16).padStart(2, "0");
    const name = { red: "rode", green: "groene", blue: "blauwe" }[torch];
    $(`[data-part="${torch}"]`).textContent = code;
    $(`[data-explains="${torch}"]`).lastChild.textContent =
      ` ${Math.floor(stand / 16)} keer 16 plus ${stand % 16} is ${stand}. De ${name} lamp staat op stand ${stand} van de 255.`;
  });
  put("mix-text", `In het midden komt alles samen: ${toHex(colour)}.`);

  const light = luminance(colour);
  const grey = fromLight(light);
  $("#own-weight").style.setProperty("--colour", toHex(colour));
  $("#own-weight").style.setProperty("--grey", toHex([grey, grey, grey]));
  $("#own-weight span").textContent = `${Math.round(light * 100)}%`;
}
$("#dark-room").parentElement.addEventListener("input", () =>
  mix(["red", "green", "blue"].map((torch) => Number(value(`torch-${torch}`)))),
);
$("#mixes").addEventListener("click", (event) => {
  const wanted = event.target.closest("[data-mix]")?.dataset.mix;
  if (wanted) mix(wanted === "tool" ? background : fromHex(wanted));
});

function toggle(button, target, name) {
  $(button).addEventListener("click", () => {
    const on = $(target).classList.toggle(name);
    $(button).setAttribute("aria-pressed", on);
  });
}
toggle("#drain", "#weights", "grey");
toggle("#look-along", "#other-eyes", "deuteranopia");

// ---------- Grey text on white paper ----------
function showSheet() {
  const shade = Number(value("lightness"));
  const grey = [shade, shade, shade];
  const ratio = contrast(grey, [255, 255, 255]);
  $("#sheet").style.color = toHex(grey);
  // A ratio multiplies, so its scale is logarithmic: 1 on the left, 21 on the right.
  $("#scale-bar").style.width = `${(Math.log(ratio) / Math.log(21)) * 100}%`;
  put("sheet-text", `${toHex(grey)} op wit heeft een contrast van ${dutch(ratio)}. ${verdict(ratio)}`);
}
$("#lightness").addEventListener("input", showSheet);
showSheet();
