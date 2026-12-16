const timeLimit = 15_000;

/** The worker behind the counter, one question at a time: a new question drops the one before it. */
export class Desk {
  #worker = null;
  #ready = null;
  #turn = 0;
  #drop = null;

  #open() {
    const worker = new Worker(new URL("xml-worker.js", import.meta.url), { type: "module" });
    this.#worker = worker;
    this.#ready = new Promise((resolve) => {
      worker.onmessage = () => resolve(true);
      worker.onerror = (event) => {
        event.preventDefault();
        this.#close();
        resolve(false);
      };
    });
  }

  #close() {
    this.#worker?.terminate();
    this.#worker = null;
  }

  /**
   * The worker's answer, { failed: true } when it can't be loaded, { timedOut: true } or { crashed: true } when the question
   * was too much, or null when a newer question came in between.
   */
  async ask(question) {
    const turn = ++this.#turn;
    this.#drop?.();
    if (!this.#worker) this.#open();
    // Loading takes a while the first time. Only then the clock starts.
    const ready = await this.#ready;
    if (turn !== this.#turn) return null;
    if (!ready) return { failed: true };
    const worker = this.#worker;
    return new Promise((resolve) => {
      const finish = (answer, keepWorker) => {
        clearTimeout(clock);
        this.#drop = null;
        if (!keepWorker) this.#close();
        resolve(answer);
      };
      const clock = setTimeout(() => finish({ timedOut: true }), timeLimit);
      this.#drop = () => finish(null);
      worker.onmessage = ({ data }) => finish(data, true);
      worker.onerror = (event) => {
        event.preventDefault();
        finish({ crashed: true });
      };
      worker.postMessage(question);
    });
  }
}
