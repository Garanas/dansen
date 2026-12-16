# Agent guide: the cv (jipwijnia.nl)

The owner's cv, links to the other sites ("Hobby's" on the page), developer tools ("Gereedschap", at `/gereedschap`),
each with a playful explanation below it, and a blog (`/blog`) written in Markdown.
ASP.NET Core with Razor components rendered on the server (static, no WebAssembly, no circuit); no database.
What every site shares is in the [root guide](../../AGENTS.md); of `src/Shared` this site uses `SecurityHeaders` and
`SitePages`, not `AddSite`/`UseSite` (it has no data folder and no administrator), and `Sites.Ui` for the blog only.

| Path | What |
|---|---|
| `Cv.Server/Content/cv.yaml` | Everything on the cv. `Content/Resume.cs` reads and checks it at startup and refuses to start on a mistake. `Content/Sidings.cs` gives jobs that ran at the same time a side track of their own. |
| `Cv.Server/Pages` | The cv (`Home`), the list of tools, the page of one tool, the 404; `Blog/` the list of posts and a post. |
| `Cv.Server/Content/blog` | The posts, one `.md` file each; how to write one is in the [README](README.md). |
| `Cv.Server/Blog` | `Posts` reads and checks the posts at startup and renders them (Markdig); `CodeRenderer` writes code blocks, `Highlighter` colours them (ColorCode), `Permalink` and `SnippetFetcher` fetch code from GitHub. |
| `Cv.Server/Styles` | The source of `wwwroot/css/app.css`, the house style of the blog (Tailwind, built by the project); `accent.css` is the cv's blue, which Huisstijl shows too. |
| `Cv.Server/Components` | The document and layout, the head of a page (`PageMeta`), `Output` (a result with a copy button), and `Story/` (the explanation's chapters and the example taken apart, `Anatomy`). |
| `Cv.Server/Tools` | `ToolCatalog.cs` lists the tools; a folder per tool holds its `Form` and `Story`. |
| `Cv.Server/wwwroot` | `css/site.css` and `js/site.js` (every page), `js/tool.js`, `js/csv.js` and `js/zip.js` (what the tools share), `js/tools/` and `css/tools/` (one of each per tool), `js/theme.js` (before anything is drawn). |
| `Cv.Server/Drawings` | The town, the trains and the houses as SVG, written into the page by `Drawing.Of`. |
| `tests/Cv/Cv.Server.Tests` | The pages without scripts, as a search engine gets them, the reading of cv.yaml and of the posts. |
| `tests/Cv/blog` | Made-up posts for both test projects, in place of the real ones (`Content:Blog`), with a fake GitHub (`FakeGitHub`). |
| `tests/Cv/Cv.E2E.Tests` | Every page in Chromium in Production mode (so the Content-Security-Policy blocks), a test class per tool. |

```
dotnet watch --project src/Cv/Cv.Server     # Development: drafts are shown
dotnet test tests/Cv/Cv.Server.Tests ; dotnet test tests/Cv/Cv.E2E.Tests
docker build -f src/Cv/Dockerfile -t cv:local .
git push origin main:deploy/home            # release (cv.yml), only when the user asks
```

## Rules

- **Never invent facts about the owner.** Made-up examples in cv.yaml are `draft: true`: shown in Development only.
- **Everything readable without JavaScript**, for search engines: the cv, the list, and every story. Scripts make
  the tools calculate and the stories live; a story has a worked example in its Razor.
- **What a visitor types stays in the browser.** No tool sends anything. "Mijn IP-adres" (`Tools/Connection`) is the one
  page the server fills per visitor (`Visit`): the address, the name of it and the headers, written into the page and
  kept nowhere (`Cache-Control: no-store`, no log). It hides what the proxy adds (`X-Forwarded-*`) and secrets.
- **No inline scripts or handlers**: the Content-Security-Policy refuses them. Styles in attributes are allowed.
- **Dutch on the page, English in the code.** Explanations in plain words with one comparison, and every number right.
- **A new tool:** an entry in `ToolCatalog.cs`, a folder with the form and the story (three chapters or more), a script
  and a stylesheet named after the slug, and a test class. The page, the sitemap and the lists follow.
  Never change a slug.
- **Verder kijken en lezen:** a story can end with other people's videos and articles (`Sources` of `StoryFrame`,
  a `Source` each): a plain link, nothing embedded, with a note in Dutch that names the language when it is not Dutch.
  `.github/workflows/links.yml` (lychee) checks every link in the stories each Monday and on a pull request that changes
  one; it only warns, nothing waits for it. Replace a dead link, don't exclude it.
- **Libraries** are copied into `wwwroot/js` as released, with their version and license, and loaded by the one tool that
  needs them: `qrcode-generator.js`, `js-yaml.js` (5.6.0) and `libxml2/` (libxml2-wasm 0.7.2; git must not touch its
  line endings, see `.gitattributes`). Nothing updates them by itself.
- **A page has one `HeadContent`**, the one in `PageMeta`: put extra head elements inside that component.
- **Motion:** only the train, the clouds and the birds above the cv and the train in the footer (`skyline.svg`, from right
  to left) move by themselves, and nothing at all under `prefers-reduced-motion`: the trains then stand at the left,
  the birds in the sky.
  The birds fly in front of every building but the tower: `town.svg` draws the tower after them.
- **The line of jobs** is a metro map: thin lines, a station per job (yellow while it runs). The main line, right beside the jobs, fades out at
  the top (the career goes on), under a sign with `availability` (a title and a text: the work, the rate) from cv.yaml. A job that ran beside another gets a line
  of its own to the left of it, in a house colour (`--line-1` …): from the top while it runs, else from its station, bending back into the
  main line below the last job it ran beside. On a phone the lines move closer together; nothing is hidden.
- **Words:** the tools are "gereedschap" on the page ("dit gereedschap", "het" for it), never "tools". Code says `Tool`.
  The other sites are "Hobby's" (`/#hobbys`, Dutch spelling), never "Mijn sites"; code says `OwnSite`.
- **The tower and the houses are decor**, not links. Amersfoort is a wink, not a subject.
- **Koken's card** says "Komt binnenkort" until `Live` is set in `OwnSites.cs`.
- **A form that posts** (a contact form, say) works with what is here: antiforgery is on. Then keep the Data Protection
  keys on a volume (`Program.cs` holds them in memory now), add a rate limit, and mind that the container's disk is
  read-only (jipwijnia-vps, `compose.yaml`).
- **The blog is in the house style, the rest is not (yet).** On `/blog…` `App.razor` loads `css/blog.css` (site.css in
  the cascade layer `cv`, below the house style's components) and `css/app.css` (Sites.Ui without its frame: the
  header and footer stay the cv's) in place of `site.css`. Sites.Ui's components are imported only in `Pages/Blog`
  (Sites.Ui has a `Chapter` of its own). A class of site.css with a name the house style uses as well leaks into the
  blog: the tool's story is `.tool-story` for that reason, not `.story`. After changing `Styles/` or the Sites.Ui
  styles, build and commit `wwwroot/css/app.css`.
- **A post** is `Content/blog/{slug}.md`: a head (`title`, `date`, `summary`, optional `draft` and `updated`) and
  Markdown, with `##` chapters (a table of contents from three on). The file name is its address: never change it
  once online. `Posts.Load` refuses unknown keys and mistakes with their file and line, and the server then does not
  start (`BlogTests.The_real_posts_are_correct` catches it first). Drafts only in Development, as in cv.yaml.
- **Code in a post** is coloured on the server (classes `.tk-*` of `Sites.Ui/Styles/code.css`), in the markup of
  `Sites.Ui`'s `CodeBlock` (keep `CodeRenderer` in step). A fence named `github` holds a GitHub permalink with its
  lines and a full commit: `SnippetFetcher` fetches it after the start (the start never waits; failures are retried
  less and less often) and keeps it in memory; until then the post links to it. The browser never talks to GitHub,
  so the Content-Security-Policy stays as it is. Never embed a gist: it runs a script from another host.
- **The picture for link previews**, `wwwroot/images/preview.png` (1200 × 630), is a screenshot of the cv's head.
