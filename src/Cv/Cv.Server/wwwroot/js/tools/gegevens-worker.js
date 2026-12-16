// Converts away from the page, so that a large file never holds up typing or scrolling.
import { convert, isMistake } from "./gegevens-convert.js";

onmessage = ({ data: { source, options } }) => {
  try {
    postMessage(convert(source, options));
  } catch (error) {
    if (!isMistake(error)) throw error;
    postMessage({ mistake: error.message, at: error.at });
  }
};
