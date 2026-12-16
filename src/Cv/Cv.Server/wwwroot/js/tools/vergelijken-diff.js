// What stayed the same in two lists, and so what was removed and added: the algorithm of Myers (1986), in the
// version that needs little memory. It looks for the middle of the shortest path from both ends at once, and then
// does the same for the two halves.

/**
 * Compares two lists of strings. Gives for each whether an item changed: { removed, added } as arrays of booleans.
 * `effort` bounds the search in one piece, so that the work never grows with the square of the length. Two texts that
 * differ more than that still get a correct diff, but maybe not the shortest one; `shortest` says which.
 */
export function diff(before, after, effort = Math.round(Math.min(2000, Math.max(300, 1e8 / (before.length + after.length + 1))))) {
  const [a, b] = numbered(before, after);
  const result = { removed: a.map(() => false), added: b.map(() => false), shortest: true };

  // An item the other side does not have at all can never match. Without those, even two texts that have nothing to
  // do with each other are done at once.
  const [inA, inB] = [new Set(a), new Set(b)];
  const left = keep(a, inB, result.removed);
  const right = keep(b, inA, result.added);

  const todo = [[0, left.items.length, 0, right.items.length]];
  while (todo.length > 0) {
    let [aFrom, aTo, bFrom, bTo] = todo.pop();
    while (aFrom < aTo && bFrom < bTo && left.items[aFrom] === right.items[bFrom]) (aFrom++, bFrom++);
    while (aFrom < aTo && bFrom < bTo && left.items[aTo - 1] === right.items[bTo - 1]) (aTo--, bTo--);
    if (aFrom === aTo || bFrom === bTo) {
      for (let i = aFrom; i < aTo; i++) result.removed[left.places[i]] = true;
      for (let i = bFrom; i < bTo; i++) result.added[right.places[i]] = true;
      continue;
    }
    const [x, y, sure] = middle(left.items.slice(aFrom, aTo), right.items.slice(bFrom, bTo), effort);
    result.shortest &&= sure;
    todo.push([aFrom + x, aTo, bFrom + y, bTo], [aFrom, aFrom + x, bFrom, bFrom + y]);
  }
  slideDown(a, result.removed);
  slideDown(b, result.added);
  return result;
}

/** Equal strings get the same number: comparing those is fast. */
function numbered(...lists) {
  const numbers = new Map();
  return lists.map((list) =>
    list.map((item) => {
      if (!numbers.has(item)) numbers.set(item, numbers.size);
      return numbers.get(item);
    }),
  );
}

/** The items the other side has too, with their places; the rest is marked as changed. */
function keep(items, others, changed) {
  const places = [];
  items.forEach((item, i) => (others.has(item) ? places.push(i) : (changed[i] = true)));
  return { places, items: places.map((i) => items[i]) };
}

/**
 * A point on a shortest path from the top left to the bottom right, where a step to the right removes an item of a,
 * a step down adds one of b, and a diagonal (an equal item) is free. On diagonal k, x - y = k; `ahead[k]` is how far
 * to the right one gets on it. `back` is the same from the other end.
 */
function middle(a, b, effort) {
  const [n, m] = [a.length, b.length];
  const most = Math.min(Math.ceil((n + m) / 2), effort);
  const zero = most + 1;
  const nowhere = -1;
  const ahead = new Int32Array(2 * most + 3).fill(nowhere);
  const back = new Int32Array(2 * most + 3).fill(nowhere);

  const step = (reach, k, d, same) => {
    const [fromLeft, fromAbove] = [reach[zero + k - 1], reach[zero + k + 1]];
    let x = d === 0 ? 0 : nowhere;
    if (fromLeft !== nowhere && fromLeft < n) x = fromLeft + 1;
    if (fromAbove !== nowhere && fromAbove - k - 1 < m) x = Math.max(x, fromAbove);
    if (x !== nowhere) while (x < n && x - k < m && same(x, x - k)) x++;
    reach[zero + k] = x;
    return x;
  };
  const meet = (x, other) => x !== nowhere && other !== nowhere && x + other >= n;

  for (let d = 0; d <= most; d++) {
    // Outside these diagonals there is nothing but the edge.
    const [low, high] = [-d + 2 * Math.max(0, d - m), d - 2 * Math.max(0, d - n)];
    for (let k = low; k <= high; k += 2) {
      const x = step(ahead, k, d, (i, j) => a[i] === b[j]);
      const other = n - m - k;
      if ((n - m) % 2 !== 0 && Math.abs(other) < d && meet(x, back[zero + other])) return [x, x - k, true];
    }
    for (let k = low; k <= high; k += 2) {
      const x = step(back, k, d, (i, j) => a[n - 1 - i] === b[m - 1 - j]);
      const other = n - m - k;
      if ((n - m) % 2 === 0 && Math.abs(other) <= d && meet(x, ahead[zero + other])) return [n - x, m - (x - k), true];
    }
  }

  // Too different: go on from the point that came furthest.
  let best = [0, 0];
  for (let k = -most; k <= most; k += 2) {
    const x = ahead[zero + k];
    if (x !== nowhere && 2 * x - k > best[0] + best[1]) best = [x, x - k];
  }
  return [...best, false];
}

/**
 * When a changed group could just as well sit lower, because the line after it equals its first line, it goes there.
 * So an added line among equal ones is the last of them, as people expect and as git does.
 */
function slideDown(items, changed) {
  for (let end = items.length; end > 0; end--) {
    if (!changed[end - 1]) continue;
    let start = end - 1;
    while (start > 0 && changed[start - 1]) start--;
    let [from, to] = [start, end];
    while (to < items.length && !changed[to] && items[from] === items[to]) {
      changed[from++] = false;
      changed[to++] = true;
    }
    end = start + 1;
  }
}
