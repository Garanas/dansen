// What the page itself can ask the browser, next to what the server saw (ConnectionForm.razor). Nothing is sent anywhere.
import { $, dutch, escapeHtml } from "../tool.js";

const yesNo = (value) => (value ? "ja" : "nee");
const media = (query) => matchMedia(query).matches;

/** [label, value] pairs; a browser that does not tell leaves its line out. */
function facts() {
  const list = [
    ["Tijdzone", Intl.DateTimeFormat().resolvedOptions().timeZone],
    ["Talen", navigator.languages?.join(", ") || navigator.language],
    ["Scherm", `${screen.width} × ${screen.height} punten, ${dutch(devicePixelRatio)} pixel per punt`],
    ["Venster", `${innerWidth} × ${innerHeight} punten`],
    ["Kleuren", media("(prefers-color-scheme: dark)") ? "liever donker" : "liever licht"],
    ["Minder beweging", yesNo(media("(prefers-reduced-motion: reduce)"))],
    ["Aanraakscherm", yesNo(navigator.maxTouchPoints > 0)],
    ["Rekenkernen", navigator.hardwareConcurrency],
    ["Geheugen", navigator.deviceMemory && `ongeveer ${dutch(navigator.deviceMemory)} GB`],
    ["Cookies", navigator.cookieEnabled ? "toegestaan" : "geweigerd"],
    ["Niet volgen", navigator.globalPrivacyControl ? "ja, je browser vraagt het (Global Privacy Control)" : undefined],
  ];
  const connection = navigator.connection;
  if (connection) {
    const speed = [
      connection.effectiveType && `voelt als ${connection.effectiveType.toUpperCase()}`,
      connection.downlink && `ongeveer ${dutch(connection.downlink)} Mbit/s`,
      connection.rtt > 0 && `${connection.rtt} ms heen en terug`,
    ].filter(Boolean);
    if (speed.length > 0) list.push(["Verbinding", speed.join(", ")]);
  }
  return list.filter(([, value]) => value !== undefined && value !== "" && value !== 0);
}

const found = facts();
$("#browser-facts").innerHTML = found.map(([label, value]) => `<dt>${escapeHtml(label)}</dt><dd>${escapeHtml(value)}</dd>`).join("");
$("#fingerprint-count").textContent =
  `Deze pagina vroeg net ${found.length} dingen aan je browser, zonder dat je iets merkte. Elk ervan apart hebben heel veel ` +
  "mensen. Maar samen worden ze al snel zeldzaam: niet zoveel mensen hebben precies dezelfde browser, hetzelfde scherm, " +
  "dezelfde tijdzone en dezelfde talen.";
