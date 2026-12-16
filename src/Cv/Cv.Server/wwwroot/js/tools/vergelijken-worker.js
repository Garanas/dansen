// Compares away from the page, so that typing stays smooth and the page can stop it.
import { compare, patchOf } from "./vergelijken-lines.js";

onmessage = ({ data: { before, after, options, name } }) => {
  const result = compare(before, after, options);
  postMessage({ ...result, patch: patchOf(result, name) });
};
