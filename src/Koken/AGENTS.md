# Agent guide: Koken

The recipes site, koken.jipwijnia.nl. The root `AGENTS.md` describes the repository, the shared code in
`src/Shared/` and Dansen; this file is what holds for Koken. What is built in which order, and why:
[`docs/Koken/plan.md`](../../docs/Koken/plan.md) and the design beside it.

## Layout

| Path | What |
|---|---|
| `Koken.Recipes` | `Api/`: the DTOs, `ApiRoutes` and `ApiJson` both sides use. Beside it the fixed choices and limits (`Choices.cs`) and all arithmetic: `Amounts` (scaling, "1½", "1,2 kg"), `Total` (adding up), `ItemText` (reading "2 l melk"), `RecipeSearch`. Runs in the browser **and** on the server; trimmable. |
| `Koken.Server` | The API, EF Core + SQLite (`koken.db`) in `Data/`, migrations in `Data/Migrations/`. Sign-in, photos, headers and the daily copy come from `Sites.Server`; `KokenSite.cs` is what differs. |
| `Koken.Viewer` | The Blazor WebAssembly app. Bare so far. |
| `tests/Koken/` | The arithmetic, and the server in memory. |

## Rules

- **Everyone sees every recipe**; there are no concepts. Only the administrator changes anything.
- **A recipe is written as a whole.** `PUT` changes the lines and steps the form names by id and keeps those ids:
  the ticks on people's phones point at them. Never replace them by new rows.
- **A recipe's slug never changes**, also not with its title.
- **The shopping list and the ticks never reach the server.** They live in the visitor's `localStorage`.
- **Ingredients and units are data, not code.** A new database starts with the units in `StartUnits.cs`, in
  production too; everything else is added on the site. One that is still in a recipe cannot be deleted (409).
- **No unit: pieces. No amount: to taste.** Weight and volume convert by `Factor` (grams, millilitres) and add
  up; a count does not, and grams never become millilitres.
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
