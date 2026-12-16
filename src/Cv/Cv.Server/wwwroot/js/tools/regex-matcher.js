export const timeLimit = 1000;

/** Searches in a worker, one question at a time: a new question drops the one before it. */
export class Matcher {
  #worker = null;
  #drop = null;

  /** { matches, total }, { timedOut: true }, { failed: true }, or null when a newer question came in between. */
  find(pattern, flags, text) {
    this.#drop?.();
    this.#worker ??= new Worker(new URL("regex-worker.js", import.meta.url));
    const worker = this.#worker;
    return new Promise((resolve) => {
      let clock;
      const finish = (answer, keepWorker = false) => {
        clearTimeout(clock);
        this.#drop = null;
        worker.onmessage = worker.onerror = null;
        if (!keepWorker) {
          worker.terminate();
          this.#worker = null;
        }
        resolve(answer);
      };
      this.#drop = () => finish(null);
      worker.onmessage = ({ data }) => {
        if (data.started) clock = setTimeout(() => finish({ timedOut: true }), timeLimit);
        else finish(data, true);
      };
      worker.onerror = (event) => {
        event.preventDefault();
        finish({ failed: true });
      };
      worker.postMessage({ pattern, flags, text });
    });
  }
}
