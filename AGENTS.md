# Agent guide: Dansen

A .NET 10 solution for **dansen.jipwijnia.nl**: a personal site about learning to dance. The home
page is a front door to a diary of lessons, parties and workshops, and to salsa and bachata figures
count by count, from a top-down view of the floor showing where the leader's and the follower's
feet go. Blazor WebAssembly, hosted by an ASP.NET Core server, in one Docker image.

Repository: github.com/Garanas/jipwijnia-websites. The server it runs on is configured in
github.com/Garanas/jipwijnia-vps (Traefik, compose, the deploy key).

This repository is becoming the home of all the personal sites of jipwijnia.nl (guitar is to
follow). Each site has its own folders, `src/<Site>/` and `tests/<Site>/`, its own Dockerfile
(built from the repository root) and its own image; `tools/`, the package versions and the solution are
shared, and so is the server code in `src/Shared/` (below). Koken, the recipes site being built, has its own guide:
[`src/Koken/AGENTS.md`](src/Koken/AGENTS.md). So has the cv on jipwijnia.nl itself, with its tools:
[`src/Cv/AGENTS.md`](src/Cv/AGENTS.md), and so does Huisstijl, the local app that shows the house style:
[`src/Huisstijl/AGENTS.md`](src/Huisstijl/AGENTS.md). The rest is about Dansen.

## Shared by every site

| Path | What |
|---|---|
| `src/Shared/Sites.Api` | What every site's app and server say to each other: the sign-in, photo and refusal DTOs, and their routes (`SharedRoutes`, passed on by the site's own `ApiRoutes`), and `PlainText.Fold` to compare text without accents. Trimmable, no packages. |
| `src/Shared/Sites.Server` | `AddSite` and `UseSite` (`SiteSetup.cs`): the data folder, the administrator's sign-in with its rate limit, security headers, static files. Also the photos (`PhotoStore`, `PhotoEndpoints`), the daily database copy (`DatabaseBackup`), `Problems.Refuse`, `Slug`, and the pages for search engines and link previews (`PageHead`, `SitePages`: the head in index.html, robots.txt, the sitemap). |
| `src/Shared/Sites.Ui` | The house style: colours, type and spacing as `--th-*`, `--fs-*`, `--sp-*` and `--r-*` (`Styles/`), fonts, the elements (`Components/`) and page designs (`Layouts/`). See them all in Huisstijl; what was decided is in [`docs/Huisstijl/plan.md`](docs/Huisstijl/plan.md). |

- Nothing in `src/Shared/` names a site. What differs is in the site's `Site` record (Dansen:
  `DansenSite.cs`): its name, its development password and the hosts its CSP allows.
- `Site.Name` names the sign-in cookie, the cookie keys and the database copies. Never change it for a
  site that is live: the administrator is signed out and older copies are no longer cleaned up.
- Every site's Dockerfile copies `src/Shared/`, its project files before the restore as well.
- A change here reaches a site only when that site is released.
- **Before making a component or a page, look in Huisstijl.** What a second site could use goes into `Sites.Ui`.
- A site imports `Sites.Ui/Styles/index.css` in its own `Styles/app.css`, sets `data-site` in its index.html and
  chooses five accent colours in `Styles/accent.css`, nothing else. An error is `--th-danger`, never the accent.
- A change to `Sites.Ui/Styles` changes the generated `app.css` of every site that uses it: build the solution and
  commit them all.
- Class names must not be Tailwind utilities (`table`, `container`, `filter`, `grid`), which would style them too.
- Worktrees go in `.wt/` (gitignored); copy `tools/tailwindcss.exe` there, or `app.css` is not rebuilt.

## Layout

| Path | What |
|---|---|
| `src/Dansen/DanceVisualiser.Choreography` | The model (`Model/`), the YAML reader, writer and validator (`Yaml/`), the engine that turns counts into foot movements (`Engine/`), and the DTOs and API routes (`ApiRoutes`) shared with the browser (`Api/`). Runs in the browser **and** on the server; trimmable. |
| `src/Dansen/DanceVisualiser.Viewer` | Blazor WebAssembly app. Pages in `Pages/`, the stage in `Components/Stage.razor` + `wwwroot/js/stage.js`, the maps in `Components/MapView.razor`/`MapPicker.razor` + `wwwroot/js/map.js` (Leaflet 1.9.4 vendored in `wwwroot/lib/leaflet`, loaded on demand), styles in `Styles/app.css` (Tailwind v4), services in `Services/`. |
| `src/Dansen/DanceVisualiser.Server` | Serves the app, `GET /api/catalog` (the figures, precomputed with an ETag), the lessons and diary APIs, the photos, the admin sign-in, the diary's RSS feed (`/feed.xml`, `Api/FeedEndpoints.cs`), `/sitemap.xml` and `/robots.txt` (`Api/SearchEndpoints.cs`), `/healthz`. Every page of the app is index.html with that page's title, description and link preview in its head (`Pages/DansenPages.cs`; a missing figure, lesson or moment is a 404). EF Core + SQLite in `Data/`, migrations in `Data/Migrations/`. |
| `src/Dansen/content/` | The figures (`figures/<dance>/<id>.yaml`), the dance styles (`dances.yaml`) and the routines (`routines.yaml`). Format: [`src/Dansen/content/README.md`](src/Dansen/content/README.md). |
| `tests/Dansen/DanceVisualiser.Choreography.Tests` | Engine invariants over every figure and routine, YAML round trips, validator messages. |
| `tests/Dansen/DanceVisualiser.Server.Tests` | The server in memory (WebApplicationFactory): catalog, auth, CRUD, 404s, migrations over existing data. |
| `tests/Dansen/DanceVisualiser.E2E.Tests` | The app in a headless Chromium (Playwright, browser language Dutch) against the real server on a free port (`WebApplicationFactory.UseKestrel`, Development with the example data): typing in date fields, tips from Beheer to the pages. The first run downloads Chromium; CI runs the tests in Microsoft's Playwright image of the same version (`test.yml`), which has it with its system libraries. |
| `docs/Dansen/design` | `index.html`: the technical design from before the site became personal (engine, API, deploy still hold). `hoofdscherm-d.html`: the chosen home page, diary and moment. Reference only. |
| `tools/` | `install-tailwind.ps1`; the Tailwind CLI itself is downloaded there and gitignored. |

## Where data lives

- **Figures, dances, routines:** YAML in `src/Dansen/content/`, changed through pull requests. A dance's `slug` is
  its address (`/salsa`; figures at `/salsa/pasjes/{id}`, lessons at `/salsa/lessen/{lessonId}`), kept
  clear of the other pages by `ContentLoader.ReservedSlugs`: add a new top-level page there too. The server
  loads and validates them at startup and **refuses to start** when one is broken, listing every
  problem with file and line. They are baked into the image (`/app/content`).
- **Courses and lessons:** SQLite (`dansen.db`) in the data folder. A lesson refers to figures
  by id within its course's dance.
- **Tips and people:** SQLite as well. A tip (`tip`, or `quote`: someone's words) stands on its own: lessons
  and moments each link to a list of them (join tables `LessonTip`, `MomentTip`; deleting a lesson or
  moment removes only the links). A tip can name a person, a dance, a figure of that dance and a count;
  a tip of one dance only links to lessons and moments of that dance (or of none). A person (name, role
  such as "docent") is shown with their tips, but visitors never get a list of people: `GET /api/people`
  is admin-only. Deleting a person keeps their tips without a name. `/tips` lists every tip.
- **Diary and profile:** SQLite as well. A moment (`feest`, `workshop`, `oefenen`, `anders`) has a
  date, a story and figures of one dance; its slug (`dagboek/{slug}`) is fixed when it is made. A lesson or moment marked `Draft` ("Concept" in Beheer) is only for the administrator: the server leaves it out of every list, the tips' links, the feed and the sitemap for anyone else, and its own address is a 404 (`Visibility.SeesDrafts`). The
  diary page also lists every dated lesson, as `les`. The profile is the head of the home page (one
  row; empty until filled in under `/beheer/over-mij`). A tip marked `featured` is quoted on the
  home page.
- **Places:** SQLite as well: a name, a town and a latitude/longitude (rounded to 6 decimals). A
  course and a moment can each point at one (`LocationId`); deleting a place sets those to null
  (the moment keeps its free-text `Place`). `/plekken` shows them all on a map.
- **Music:** SQLite as well: a YouTube, Spotify or Tidal link (song, album or playlist, understood
  by `MusicLink` in `Choreography/Api`, stored clean and unique), a title, an artist, a dance or none
  (any dance), lower-case labels and a note. A moment and a course each link to any number
  (join tables `MomentMusic`, `CourseMusic`); deleting music removes only those links. On save the
  server asks YouTube/Spotify's oEmbed (`Api/MusicLookup.cs`, no key) for the title and copies the
  cover into `photos/`; Tidal tells nothing, so its title is typed. `/muziek` shows the services' own
  player only after a click, so a visit loads nothing from them. Tests fake the services.
- **Photos:** `photos/` in the data folder, random names, served at `/api/photos/{name}` and cached
  for good. The browser makes them at most 1600 px and a JPEG before uploading, then a small version
  (640 px, WebP or JPEG) at `/api/photos/{name}/small` for lists and thumbnails (`Links.SmallPhoto`);
  a photo without one is served there itself, cached a day. The server only checks the bytes. A photo nobody uses any more is deleted with its moment or music, or when replaced.
- **Data folder:** `/data` in the container (the `dance-data` volume on the VPS), also holding the
  DataProtection keys of the sign-in cookie and `backups/`: a daily copy of the database (`VACUUM INTO`,
  `DatabaseBackup` in `Sites.Server`, the last 7), which the VPS packs with the photos (jipwijnia-vps). In Development: `src/Dansen/DanceVisualiser.Server/dev-data/`
  (not `data/`: on a case-insensitive disk that is the `Data/` source folder).

## Commands

```
dotnet tool restore                                        # dotnet-ef
dotnet watch --project src/Dansen/DanceVisualiser.Server   # http://localhost:5xxx, Development
dotnet build
dotnet test                                                # all tests; run before every push
dotnet ef migrations add <Name> --project src/Dansen/DanceVisualiser.Server --output-dir Data/Migrations
dotnet run --project src/Dansen/DanceVisualiser.Server -- hash-password   # admin password hash
docker build -f src/Dansen/Dockerfile -t dansen:local .
```

Development seeds example courses, diary moments and a profile with made-up text (`Data:SampleLessons`,
each part only into an empty table) and uses the documented admin password
`oefenen-thuis` (hash in `appsettings.Development.json`). Production gets its hash from
`ADMIN__PASSWORDHASH`; never commit a production hash. `appsettings.Development.json` is not
published, and the server refuses to start outside Development with the development password.

The Viewer's build regenerates `wwwroot/css/app.css` when `tools/tailwindcss(.exe)` exists. The
generated file is committed (CI and Docker have no Tailwind CLI): after changing classes in
`.razor` files or `Styles/app.css`, build locally and commit `app.css` too.

## End-to-end tests

They run in Chromium on a busy build server, and one that fails now and then stops every release. So:

- **Few and simple:** one behaviour per test. Calculations and variants belong in a unit or server test.
- **After an action, wait with `Expect(...)` for what the visitor sees.** `CountAsync`, `InnerTextAsync` and
  `InputValueAsync` read once and do not wait: never assert on them while the page may still be changing.
- **Wait for something that was not true before the action.** A changed address does not mean the page is drawn.
- **Before a reload or `GotoAsync`, wait until the change is saved**, for what shows that it is.
- **No `WaitForTimeoutAsync` and no timeout of its own in a test.** To test something slow, hold the answer back with
  `RouteAsync` and a `TaskCompletionSource`; to test time, use `page.Clock`. `NetworkIdle` does not say a page is ready.
- **A locator finds one element, also in the state in between:** filter on its text.
- **In the app: listen before the first `await`** of a page's script, and never let two changes read the same old
  state. A visitor can be as quick as a test.
- **A flaky test is a bug in the test or the app.** Find the cause; no retries, no longer timeout to hide it. Slowing the
  API, the workers or the processor down makes most of them fail every time.
- `Site.cs` closes every page after each test and sets how long `Expect` waits; a new site's `Site.cs` does the same.

## Releasing

- Push to `main`: the Test workflow runs.
- `git push origin main:deploy/dansen`: tests, builds `ghcr.io/garanas/dansen:latest` and
  `:sha-<commit>`, then SSHes to the VPS with a key forced to `dance-deploy` (pull + restart that one
  service). The run ends by checking `https://dansen.jipwijnia.nl/healthz`.
- Every Monday `rebuild.yml` runs that same workflow on `deploy/dansen` again, so the .NET base
  images' security fixes reach the site without a code change. Dependabot opens weekly pull requests
  for NuGet packages, base images and actions (minor and patch versions).
- Database migrations run at startup (`Database.Migrate()`); keep them additive, the volume holds
  real lessons.
- Commit or push only when the user asks. Changes to the VPS (compose, `.env`, the deploy script)
  belong in jipwijnia-vps and are rolled out by hand; an agent cannot SSH there.

## Rules

- **It is a personal site.** It is about the owner's own dancing: a diary of lessons, parties and
  workshops, with the figures as illustration, not a course for everyone. Text about the owner is in
  the first person ("Mijn pasjes", "Mijn lessen"); text that explains the floor may address the
  visitor ("Zo lees je de voetjes"). Never invent personal facts outside the development seed.

- **Dutch UI.** Every text a visitor sees, every validation and API error message and every step
  description is Dutch ("links voor", "gewicht terug op rechts"). Code, comments and identifiers are
  English. The roles are "leider" and "volger". Dates go through `Services/Dutch.cs` (the app runs
  with invariant globalization).
- **The engine runs in the browser.** Keep `DanceVisualiser.Choreography` trimmable: JSON only
  through the source-generated `ApiJson` context (add new DTOs to it), YAML only through YamlDotNet's
  representation model (`YamlReader`), no reflection. A Release publish trims the app; check the site
  from a publish (or the Docker image) when touching serialization or YAML.
- **JavaScript owns the clock and the drawing.** `stage.js` plays and draws; .NET builds the
  timeline (`TimelineBuilder`) and streams it in chunks (`TimelineStream` → `More(until)`), and hears
  back through `OnCount`, `OnPlaying`, `OnPick`. Keep `TimelineChunk`/`TimelineStart` and the
  camelCase fields `stage.js` reads in step.
- **Geometry.** Metres, in each dancer's own start frame: x right, y forward; left foot rests at
  `[-0.09, 0]`, right at `[0.09, 0]`. Angles in degrees, clockwise, cumulative (`-90` is a quarter turn
  left). The follower's frame is the leader's composed with `(0, separation, 180)`.
- **Engine invariants** (tested over every figure, several seeds and variations): poses stay finite,
  a dancer's own feet stay apart, a half foot never carries weight, the same seed gives the same
  movement, two cross body leads bring the couple back. A new figure that breaks one is a bug in the
  figure or the engine, not a test to loosen.
- **Changing the YAML format** means changing, together: `ContentYaml` (reader, refuses unknown
  keys), `FigureYamlWriter` (round trip tested), `FigureValidator`, the editor
  (`Services/FigureDraft.cs`, `Pages/Editor.razor`, and the floor's handles in
  `Components/EditFloor.razor` + `wwwroot/js/editfloor.js` when a new field is a place or an angle)
  and `src/Dansen/content/README.md`.
- **Lessons and diary APIs.** Reads are public (`GET /api/courses`, `/api/moments`, `/api/tips`, `/api/profile`,
  `/api/locations`, `/api/music`, `/api/photos/{name}`); every change is an admin-only JSON endpoint (a photo upload sends the image
  itself as the body, `image/jpeg|png|webp`)
  (the default authorization policy requires the admin role) behind a `SameSite=Strict`, HttpOnly
  cookie. Validate input server-side with Dutch `ProblemDto` messages; respect the limits in
  `Data/DanceDb.cs`. Sign-in is rate limited (10/min per address, per /64 for IPv6); the cookie carries a stamp of the
  password hash, so a new `ADMIN__PASSWORDHASH` signs out every session.
- **API routes** come from `ApiRoutes` (`Choreography/Api/ApiRoutes.cs`), never a string literal:
  one nested class per resource with `const` route patterns (`Base`, `ById` = `{id:int}`) for the
  server's `Map…` calls, and `For(id)` for the address of one item, used by `Results.Created`, the
  Viewer's `HttpClient` calls and the server tests. A new endpoint gets its route there first.
  Admin groups are `MapGroup("")` so they can take those full routes. Only tests that probe an
  invalid path on purpose keep a literal.
- **Security headers** come from `SecurityHeaders.cs`: a Content-Security-Policy (enforced outside
  Development, report-only in it), `X-Frame-Options: DENY`, Referrer- and Permissions-Policy. No inline
  scripts (the CSP refuses them: put code in `wwwroot/js/`), and every outside host the browser talks
  to (OpenStreetMap's tiles and Nominatim; the music players of YouTube, Spotify and Tidal as
  frames; GoatCounter on `stats.jipwijnia.nl`) is named in the policy. Check a change for CSP
  violations in the console of a Production run.
- **Styling: variant A ("Licht en rustig").** Warm neutrals, one red accent, leader blue
  (`--viz-1`), follower pink (`--viz-5`), Bricolage Grotesque for headings and counts, Inter for text,
  rounded cards, pill navigation, light/dark/auto toggle and no other theme choice. Use the `--th-*`
  tokens from `Sites.Ui/Styles/tokens.css` (the red is in `Styles/accent.css`, the rest of `Styles/app.css` is only
  Dansen's); `stage.js` reads the same variables. Friendly, not nerdy: no
  "visualiser" in visible text.
- **Service worker** (`wwwroot/service-worker.js`): network only, so every visit gets the newest
  deploy; files without a hash in their name are revalidated, no offline cache and no manifest (the
  site is not meant to be installed). Without a network a page gets a Dutch notice. Don't turn it
  into a cache-first PWA worker: that serves the previous version after a deploy.
- **Visitor statistics:** the GoatCounter on the VPS (https://stats.jipwijnia.nl, no cookies, no
  personal data), shared with the replay vault, so every path is prefixed `/dansen`.
  `Services/AnalyticsService.cs` counts a page view per path change (query left out) through
  `dansen.count` in `js/app.js` (a beacon like GoatCounter's `count.js`, without loading it), only when
  `Analytics:GoatCounter` is set, which only `wwwroot/appsettings.Production.json` does, and never
  from a local address. `/beheer` is not counted, nor any browser that signed in as admin (it gets
  GoatCounter's `skipgc` flag in localStorage).
- **Date fields** are `Components/DateInput.razor`, never `<input type="date" @bind>`: `@bind` writes the
  browser's empty in-between value back while someone types a part of the date, and that clears the whole
  field (`DateFieldTests` in the E2E tests).
- **Player settings** live in localStorage (`dansen.instellingen.v1`, `Services/Settings.cs`); the
  editor's draft in `dansen.editor.concept.v1`. Bump the key's version when the shape changes
  incompatibly.

## Checking a change in the browser

`.mcp.json` configures **Playwright** (isolated browser, 1440×900, output in `.playwright-mcp/`)
and **Microsoft Learn** (official .NET, Blazor, EF Core and ASP.NET Core documentation; prefer it to
memory for API details).

1. Start the server: `dotnet run --project src/Dansen/DanceVisualiser.Server` (Development).
2. Visit `/`, `/dagboek`, a moment (`/dagboek/2026-12-05-mijn-eerste-salsafeest`), `/stijlen`, a style's hub (`/salsa`), a figure (`/salsa/pasjes/rechtsdraai`), a lesson (`/salsa/lessen/2`), `/oefenen`, `/plekken`, `/muziek`, `/tips`, `/uitleg`, `/editor` and `/beheer`; check the console for
   errors, take a screenshot, and look at both light and dark mode (the round toggle in the header).
3. For the stage: the counts row and the two text rows under the floor must not jump in height
   while playing; the camera should follow calmly.
4. For the editor: pick a figure under "Begin met", pick a count and a dancer, drag a foot, its turn
   knob (the circle in front of it) and the balance diamond, and check that the floor, the panel,
   the validation box and the YAML update. `editfloor.js` draws with `stage.js`'s exported helpers
   (`anchor`, `drawer`, …): keep those exports when changing `stage.js`.
5. For `/beheer`: sign in with `oefenen-thuis`. Each part has its own screen (`/beheer/lessen`, `/beheer/dagboek`,
   `/beheer/tips`, `/beheer/plekken`, `/beheer/muziek`, `/beheer/over-mij`, in `Links.AdminParts`, inside
   `Components/AdminFrame.razor`; old `beheer?deel=…` addresses go on to them); under Tips add a person and a quote from them, under a
   lesson follow "Tip toevoegen" and tick tips in the lesson's form; under Dagboek add a moment
   with a photo; under Plekken search an address (Nominatim, from the browser), click the map and
   save; under Muziek paste a link (title and cover fill in), save, tick it in a moment and play it on
   `/muziek`; under Over mij change the head of the home page. Map tiles come from OpenStreetMap; in dark
   mode they are inverted by CSS (`.map` in `Styles/app.css`), markers read `--th-primary`.

Headless browsers may not advance `requestAnimationFrame`; judge animation by stepping counts
(→ key) rather than by waiting.
