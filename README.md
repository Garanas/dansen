# Dansen

Salsa en bachata leren, tel voor tel: een bovenaanzicht van de dansvloer dat laat zien waar de
voeten van de leider en de volger op elke tel heen gaan. Draait op
[dansen.jipwijnia.nl](https://dansen.jipwijnia.nl).

- **Pasjes** staan als YAML in [`content/`](content/README.md) en gaan via source control. Nieuwe
  pasjes maak je in de editor op de site (`/editor`), die het bestand voor je schrijft.
- **Lessen en tips** staan in een SQLite-database op de server. Iedereen kan ze lezen; de
  beheerder past ze aan op `/beheer`.

## Opbouw

| Project | Wat het doet |
|---|---|
| `src/DanceVisualiser.Choreography` | Het model, de YAML-lezer en -schrijver, de controle van pasjes en de engine die tellen omzet in bewegingen. Draait in de browser en op de server. |
| `src/DanceVisualiser.Viewer` | De Blazor WebAssembly-app. `wwwroot/js/stage.js` tekent en speelt af; Tailwind CSS v4. |
| `src/DanceVisualiser.Server` | ASP.NET Core: serveert de app, `/api/catalog` (de pasjes), de lessen-API en het inloggen. |
| `tests/…` | MSTest: de engine en elk pasje, en de server van begin tot eind. |

## Lokaal draaien

```
dotnet tool restore
dotnet watch --project src/DanceVisualiser.Server
```

In Development staan de database en sleutels in `src/DanceVisualiser.Server/dev-data/`, komen er
voorbeeldlessen bij, en is het beheerderswachtwoord `oefenen-thuis`.

De CSS bouw je opnieuw met de Tailwind CLI: eenmalig `tools/install-tailwind.ps1`, daarna doet de
build van de Viewer het zelf. Het gegenereerde `wwwroot/css/app.css` staat in git, zodat CI en
Docker de CLI niet nodig hebben.

```
dotnet test                                               # alle tests
dotnet ef migrations add <Naam> --project src/DanceVisualiser.Server --output-dir Data/Migrations
```

## Beheerderswachtwoord

De server bewaart alleen een hash, in de instelling `Admin:PasswordHash` (op de VPS de
omgevingsvariabele `ADMIN__PASSWORDHASH`). Maak er een met:

```
dotnet run --project src/DanceVisualiser.Server -- hash-password
# of met de image:
docker run --rm -it ghcr.io/garanas/dansen hash-password
```

Zonder hash kan niemand inloggen; de site werkt verder gewoon. Inloggen is beperkt tot tien
pogingen per minuut per adres.

## Uitrollen

Zoals de vault: een push naar `deploy/production` (`git push origin main:deploy/production`) test,
bouwt de image `ghcr.io/garanas/dansen`, en laat de VPS hem binnenhalen via de
deploy-sleutel die alleen `dance-deploy` mag draaien. De serverkant staat in
[jipwijnia-vps](https://github.com/Garanas/jipwijnia-vps). Het environment `production` heeft de
secrets `DEPLOY_SSH_KEY`, `DEPLOY_HOST` en `DEPLOY_KNOWN_HOSTS` nodig.

De database staat op het volume `/data` in de container; een nieuwe image laat hem staan en voert
bij het starten de migraties uit.
