// Searches away from the page: a pattern that never finishes only hangs this worker, and the page can stop it.
const mostDetails = 1000;

onmessage = ({ data: { pattern, flags, text } }) => {
  // The page starts its clock here, so that a slow connection does not count as a slow pattern.
  postMessage({ started: true });
  const onlyFirst = !flags.includes("g");
  const matches = [];
  let total = 0;
  for (const match of text.matchAll(new RegExp(pattern, onlyFirst ? `${flags}g` : flags))) {
    total++;
    if (total <= mostDetails) matches.push({ index: match.index, text: match[0], groups: match.slice(1) });
    if (onlyFirst) break;
  }
  postMessage({ matches, total });
};
