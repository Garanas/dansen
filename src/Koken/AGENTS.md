# Agent guide: Koken

The recipes site. Visitors know it as **Kokkerellen**, kokkerellen.jipwijnia.nl; in the code, the image, the database and the
deploy it is Koken, and stays so: `Site.Name` names the sign-in cookie and the backups. The root `AGENTS.md` describes the repository, the shared code in
`src/Shared/` and Dansen; this file is what holds for Koken. What is built in which order, and why:
[`docs/Koken/plan.md`](../../docs/Koken/plan.md) and the design beside it.

## Layout

| Path | What |
|---|---|
| `Koken.Recipes` | `Api/`: the DTOs, `ApiRoutes` and `ApiJson` both sides use. Beside it the fixed choices and limits (`Choices.cs`) and all arithmetic: `Amounts` (scaling, "1½", "1,2 kg"), `Total` (adding up), `ItemText` (reading "2 l melk"), `RecipeSearch`, `ShoppingList` and `ListCode` (a list in a link or QR code). Runs in the browser **and** on the server; trimmable. |
| `Koken.Server` | The API, EF Core + SQLite (`koken.db`) in `Data/`, migrations in `Data/Migrations/`. Sign-in, photos, headers and the daily copy come from `Sites.Server`; `KokenSite.cs` is what differs. |
| `Koken.Viewer` | The Blazor WebAssembly app: `Pages/` (search, a recipe, Beheer), `Components/`, `Services/` (`RecipeService` reads and keeps the lists, `SessionService` signs in and changes, `Browser` is all JavaScript). `Styles/app.css` is the source of `wwwroot/css/app.css`; commit both. |
| `tests/Koken/` | The arithmetic and the form, the server in memory, and the app in Chromium (`Koken.E2E.Tests`, the size of a phone). |

## Rules

- **Everyone sees every recipe**; there are no concepts. Only the administrator changes anything.
- **A recipe is written as a whole.** `PUT` changes the lines and steps the form names by id and keeps those ids:
  the ticks on people's phones point at them. Never replace them by new rows.
- **A recipe's slug never changes**, also not with its title.
- **The shopping list and the ticks never reach the server.** They live in the visitor's `localStorage`.
- **A herb is an ingredient** with `Herb` on: one table, one kind of line, so units, the ticks, the search and the
  shopping list treat it the same. Only the recipe, its form and Beheer show the herbs in a list of their own.
- **A tool** (`Tool`, "keukenspullen") is only a name: no amount, no tick, never on the shopping list.
- **A recipe has two texts**: `Intro`, one sentence for the card and the top of the page, and `Story`, what there is
  to tell about it, in plain text above the ingredients. Only the whole recipe carries the story, not the list.
- **A step can be a tip, optional, or both** (`Tip`, `Optional`). A tip has no number on the page and the steps
  after it count on; the form numbers every row.
- **A phone may run an older app or read an older copy.** A field added to a DTO later is optional: missing in what
  the app sends means "as it was", missing in what it reads has a default.
- **Ingredients, units and tools are data, not code.** A new database starts with the units in `StartUnits.cs`, in
  production too; everything else is added on the site. One that is still in a recipe cannot be deleted (409).
- **No unit: pieces. No amount: to taste.** Weight and volume convert by `Factor` (grams, millilitres) and add
  up; a count does not, and grams never become millilitres.
- **A form never loses what was typed.** It appears only once everything it needs is loaded, nothing loads it again
  after that, and what is typed lives in the page (`RecipeDraft`), not in `AdminFrame`: that shows the sign-in in
  its place when the session ends. The E2E tests hold the data back to check it.
- **The ticks** (`Ticks`, `koken.afgevinkt.v1`) last a day after the last change, so not until midnight.
- **A page of the app is also a case in `KokenPages`**: its title, description and JSON-LD, or it is a 404.
- **Own class names** may not be Tailwind utilities (`table`, `grid`): both rules then apply.
- **The shopping list works without the server.** It copies the lines of a recipe (`ShoppingList`,
  `koken.boodschappen.v1`); never make it look something up to show itself. Every change goes through
  `ListService.ChangeAsync`, which starts from what is stored: two tabs share it. A change to its shape needs a new
  key or has to read the old one, and `ListCode` has a version number of its own.
- **A shared list comes from anyone.** `ListCode.Read` checks everything and limits what it unpacks. It travels behind
  the `#`, so the server never sees it.
- **The app is kept on the device** (`wwwroot/service-worker.published.js`), unlike Dansen's: pages open from the
  copy, and a new version takes over on the visit after the one that fetched it. While developing the worker keeps
  nothing. API answers come from the server first. Beheer passes `fresh: true` and never gets a kept copy: a form
  filled from one would save old text. `OfflineTests` publishes the site and takes the network away.
- **The old address, koken.jipwijnia.nl**, goes on to the new one in the app (`OldAddress.cs`, `Moved` in
  appsettings.json), not in the proxy: a phone that kept the app only notices through a new service worker.
- **Nothing is loaded from another host.** The content security policy names none.
- **Dutch UI**, English code, as in the rest of the repository.

## Commands

```
dotnet watch --project src/Koken/Koken.Server      # Development, with example recipes
dotnet ef migrations add <Name> --project src/Koken/Koken.Server --output-dir Data/Migrations
dotnet run --project src/Koken/Koken.Server -- hash-password
```

The documented admin password in Development is `proeven-thuis`; the server refuses it anywhere else.
Data in Development: `src/Koken/Koken.Server/dev-data/`.

## Releasing

`git push origin main:deploy/koken` runs `.github/workflows/koken.yml`: the tests, the image
`ghcr.io/garanas/koken` and `koken-deploy` on the VPS, then a check of `/healthz`. `deploy/dansen` is Dansen's
and leaves Koken alone. The server side (address, password hash, backups, rolling back) is in
[jipwijnia-vps](https://github.com/Garanas/jipwijnia-vps). The GitHub environment `koken` holds the deploy key and
only lets `deploy/koken` at it.
