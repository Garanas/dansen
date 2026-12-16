// Runs before the page is drawn: the visitor's own choice, or else what the system asks for.
{
  let chosen = null;
  try {
    chosen = localStorage.getItem("thema");
  } catch {
    // No storage (a private window, or refused): the system decides.
  }
  const dark = matchMedia("(prefers-color-scheme: dark)");
  const apply = () => {
    document.documentElement.dataset.mode = chosen ?? (dark.matches ? "dark" : "light");
  };
  apply();
  dark.addEventListener("change", apply);
}
