# Agent guide: Huisstijl

Shows the house style of the sites: every shared element and page design of `src/Shared/Sites.Ui`, in each site's
accent. Runs on the developer's machine only: no server, no Dockerfile, no deploy, not on the VPS. Keep it that way.

```
dotnet watch --project src/Huisstijl
dotnet test tests/Huisstijl/Huisstijl.Tests
```

| Path | What |
|---|---|
| `Services/Elements.cs`, `Services/Screens.cs` | The catalogue: what there is and when to use it. |
| `Examples/Elements/`, `Examples/Screens/` | One working example per entry. The build embeds the files, so the code shown is the code that runs. |
| `Pages/` | `/stijl`, `/elementen/{group}`, `/schermen/{id}` (the example in a frame at a chosen width), `/voorbeeld/{id}` (the example alone, with the site's header and footer), `/sites`. |
| `Styles/` | What only this app needs, and proposed accents for sites that do not exist yet. |

- **The components live in `Sites.Ui`, never here.** Something a site can use goes there, with an example and a
  catalogue entry here; the tests fail on an example that is in no catalogue.
- **A new site:** its `Styles/accent.css`, imported in `Styles/app.css` here; a `SiteInfo`; its file in the test
  project, which checks the contrast of every colour pair in light and dark.
- Example content is neutral and made up: nothing about the owner.
- Check a change at 390 and 1440 px, in light and dark, and with more than one accent.
