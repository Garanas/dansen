// What every page can do: light and dark, print, copy a result, find a tool, and the clock on the tower.
{
  const all = (selector, root = document) => [...root.querySelectorAll(selector)];

  document.addEventListener("click", async (event) => {
    if (event.target.closest("[data-theme-toggle]")) {
      const mode = document.documentElement.dataset.mode === "dark" ? "light" : "dark";
      document.documentElement.dataset.mode = mode;
      try {
        localStorage.setItem("thema", mode);
      } catch {
        // Then it lasts as long as this page.
      }
      return;
    }

    if (event.target.closest("[data-print]")) {
      print();
      return;
    }

    const button = event.target.closest("[data-copy]");
    if (button) {
      const source = document.getElementById(button.dataset.copy);
      try {
        await navigator.clipboard.writeText(source.value ?? source.textContent);
        button.textContent = "Gekopieerd";
      } catch {
        button.textContent = "Kopiëren lukte niet";
      }
      setTimeout(() => (button.textContent = "Kopieer"), 1500);
    }
  });

  const search = document.querySelector("[data-tool-search]");
  if (search) {
    const input = search.querySelector("input");
    const filter = () => {
      const words = input.value.trim().toLowerCase().split(/\s+/);
      for (const card of all("[data-tool]")) {
        const text = `${card.dataset.tool} ${card.textContent}`.toLowerCase();
        card.hidden = !words.every((word) => text.includes(word));
      }
      for (const group of all(".tool-group")) {
        group.hidden = all("[data-tool]:not([hidden])", group).length === 0;
      }
      document.querySelector("[data-no-tools]").hidden = all("[data-tool]:not([hidden])").length > 0;
    };
    search.hidden = false;
    input.addEventListener("input", filter);
    filter();
  }

  const hands = { hour: all(".clock-hour"), minute: all(".clock-minute") };
  if (hands.hour.length > 0) {
    const tick = () => {
      const [hour, minute] = new Date()
        .toLocaleTimeString("nl-NL", { hour: "2-digit", minute: "2-digit", timeZone: "Europe/Amsterdam" })
        .split(":")
        .map(Number);
      hands.hour.forEach((hand) => hand.setAttribute("transform", `rotate(${(hour % 12) * 30 + minute / 2} 8 -585)`));
      hands.minute.forEach((hand) => hand.setAttribute("transform", `rotate(${minute * 6} 8 -585)`));
    };
    tick();
    setInterval(tick, 10_000);
  }
}
