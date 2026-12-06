# Agent guide: Dansen (github.com/Garanas/dansen)

A .NET 10 solution: a Blazor WebAssembly site that shows salsa and bachata figures count by count,
hosted by ASP.NET Core. Read [README.md](README.md) for the layout and commands and
[content/README.md](content/README.md) for the figure format.

## Rules

- **The UI is Dutch.** Every text a visitor sees, every validation message and every step text is
  Dutch. Code, comments and identifiers are English. Roles are "leider" and "volger".
- **Figures live in `content/`, not in the database.** Lessons and tips live in the database. A
  lesson refers to figures by id within its course's dance.
- **The engine runs in the browser.** `DanceVisualiser.Choreography` must stay trimmable: no
  reflection-based JSON (use the `ApiJson` source-generated context), YAML only through
  YamlDotNet's representation model.
- **The JavaScript owns the clock and the drawing** (`wwwroot/js/stage.js`); .NET builds the
  timeline and hands it over in chunks (`TimelineStream`). Keep the chunk contract
  (`TimelineChunk`, `TimelineStart`) in step on both sides.
- **Coordinates:** metres in each dancer's own start frame, angles in degrees clockwise and
  cumulative. The follower's frame is the leader's composed with `(0, separation, 180)`.
- **Every change to the YAML format** needs the reader (`ContentYaml`), the writer
  (`FigureYamlWriter`, round trip tested), the validator, the editor (`Services/FigureDraft.cs`,
  `Pages/Editor.razor`) and `content/README.md`.
- **Styling:** variant A ("Licht en rustig"): warm neutrals, one red accent, blue leader, pink
  follower, Bricolage Grotesque headings, Inter body. Tokens are the `--th-*` and `--viz-*`
  variables in `Styles/app.css`; rebuild `wwwroot/css/app.css` with the Tailwind CLI and commit it.
- **Security:** every change goes through an admin-only JSON endpoint behind a SameSite=Strict
  cookie. Never commit a production password hash. The development hash in
  `appsettings.Development.json` belongs to the documented password `oefenen-thuis`.
- **Data on Windows:** the development data folder is `dev-data/`, not `data/`; on a
  case-insensitive disk `data/` would be the `Data/` source folder.

## Checking a change

`dotnet test` covers the engine, every figure and the server. For the UI, run the server and look
at the pages (`/`, `/oefenen`, `/lessen`, `/uitleg`, `/editor`, `/beheer`) in light and dark mode.
A Release publish trims the WebAssembly app: check the site from a publish when you touch
serialization or YAML reading.
