# Koken: bouwplan

Hoe koken.jipwijnia.nl erbij komt in deze repository. Het ontwerp (datamodel, schermen, endpoints)
staat in [`design/index.html`](design/index.html); dit plan gaat over de volgorde en over wat Koken
met de andere sites deelt. Het gaat uit van de indeling uit
[#3](https://github.com/Garanas/jipwijnia-websites/pull/3): per site een eigen `src/<Site>`,
`tests/<Site>`, `docs/<Site>`, Dockerfile en image.

## Waar het komt

| Pad | Wat |
|---|---|
| `src/Koken/Koken.Recipes` | DTO's, `ApiRoutes`, `ApiJson`, en al het rekenwerk: omrekenen, optellen, "2 l melk" lezen, de lijst inpakken voor de QR-code. Puur .NET, draait in de browser en op de server, trimbaar. |
| `src/Koken/Koken.Server` | De API, EF Core met SQLite (`koken.db`), foto's, aanmelden, `PageHead`, sitemap, `/healthz`. |
| `src/Koken/Koken.Viewer` | Blazor WebAssembly: de schermen, Tailwind, de service worker. |
| `src/Koken/Dockerfile` | Gebouwd vanaf de root, als `ghcr.io/garanas/koken`. Vaste naam, net als bij Dansen. |
| `src/Koken/AGENTS.md` | De regels van deze site. De root-`AGENTS.md` gaat nu bijna helemaal over Dansen; Koken wijkt op een paar punten juist af (zie onder). |
| `tests/Koken/…` | `Koken.Recipes.Tests`, `Koken.Server.Tests`, `Koken.E2E.Tests`. |

## Volgorde

Elke stap is een eigen pull request, en `main` blijft steeds uit te rollen.

### 0. Eerst #3

Samengevoegd op 16 december 2026. Dansen moet daarna nog worden uitgerold, vóór de wekelijkse rebuild
van maandag 21 december.

### 1. Delen wat niet van Dansen is

Er komen nog een gitaarsite en een cv. Beveiligingscode vier keer kopiëren betekent vier keer een
lek dichten. Dus eerst `src/Shared/Sites.Server` (en `Sites.Api` voor wat de browser ook nodig heeft),
met Dansen als eerste gebruiker en zonder dat er voor bezoekers iets verandert:

| Uit Dansen | Wat er instelbaar wordt |
|---|---|
| `AdminPassword`, `AuthEndpoints`, aanmeldlimiet, `ClientAddress` | cookienaam (`__Host-koken.beheer`), het ontwikkelwachtwoord |
| `SecurityHeaders` | de CSP: Koken heeft geen kaarten of muziekspelers nodig |
| `PhotoStore` en de foto-endpoints | niets |
| `DatabaseBackup` | de `DbContext` en de bestandsnaam |

Dansen moet zijn cookienaam, claim en `SetApplicationName("dansen")` houden, anders word je daar afgemeld.
De bestaande tests van Dansen zijn het bewijs dat deze stap niets stukmaakt.

**Nog niet delen:** de schermonderdelen en `app.css`. Koken kopieert de `--th-*`-tokens en wat het
nodig heeft (`DateInput`, `PhotoField`, `ShareButton`, `BrowserStorage`, `ModeToggle`). Bij de derde
site is te zien wat echt hetzelfde bleef.

Let op: elke Dockerfile moet `src/Shared` meekopiëren, ook in de restore-laag.

### 2. Fundament

- De drie projecten en hun tests in de solution, de vijf tabellen en de eerste migratie.
- Alle endpoints uit het ontwerp. `PUT /api/recipes/{id}` werkt bestaande regels bij en houdt hun `Id`;
  daar komt een test op, want de vinkjes op telefoons wijzen ernaar.
- Het rekenwerk in `Koken.Recipes`, met tests. De voorbeelden uit het prototype zijn de eerste gevallen:
  1,2 kg + 300 g = 1,5 kg, 250 g + 2 el blijft los staan, stuks gaan in de winkel naar boven.
- Voorbeeldrecepten in Development, alleen in een lege tabel.

### 3. Recepten lezen en schrijven

- Zoeken met categorie en labels, het recept met omrekenen en afvinken, en de twee beheerschermen.
- `PageHead` met titel, foto en schema.org `Recipe`, zodat een gedeelde link er goed uitziet.
- Een E2E-test die een receptformulier opent terwijl de gegevens nog laden. In #3 bleek dat zo'n
  formulier bij Dansen zichzelf sloot en je tekst kwijtraakte.

### 4. Live

Al vóór de boodschappenlijst, zodat je recepten kunt invoeren terwijl de rest wordt gebouwd. Zie
[Uitrollen](#uitrollen) en [De VPS](#de-vps).

### 5. Boodschappenlijst, ook zonder bereik

- De lijst met schappen, herkomst per ingrediënt, losse dingen en geldigheid.
- Een service worker die de app, ingrediënten, eenheden en de recepten op je lijst bewaart, via
  Blazors eigen `service-worker-assets.js`. Dit is het grootste verschil met Dansen, waar
  `AGENTS.md` zo'n cache juist verbiedt. Vandaar een eigen `AGENTS.md` voor Koken.
- Een manifest, zodat Koken op het beginscherm kan.
- E2E: lijst vullen, netwerk uit, herladen, afvinken. En: een nieuwe versie komt bij het volgende bezoek binnen.

### 6. Delen met een QR-code

Een QR-bibliotheek in `wwwroot/lib`, zoals Leaflet bij Dansen, plus de knop om de link te delen. Geen
tabel of endpoint. `camera=()` in de Permissions-Policy kan blijven: scannen doet de camera-app.

## Uitrollen

`deploy/production` rolt nu Dansen uit. Koken krijgt een eigen branch, zodat je de ene site kunt
uitrollen zonder de andere:

| | Dansen | Koken |
|---|---|---|
| Uitrollen | `git push origin main:deploy/production` | `git push origin main:deploy/koken` |
| Workflow | `docker.yml` | `koken.yml` |
| GitHub-environment | `production` | `koken`, alleen vanaf `deploy/koken` |
| Sleutel op de VPS | mag alleen `dance-deploy` | mag alleen `koken-deploy` |

Verder aan te passen:

- **De environments**: `production` alleen vanaf `deploy/production`, `koken` alleen vanaf `deploy/koken`,
  zodat een workflow op een andere branch niet bij een deploy-sleutel kan.
- **`koken.yml`**: een eigen `concurrency`-groep en een eigen cache (`scope=koken`). Zonder scope
  overschrijven de twee images elkaars build-cache.
- **`rebuild.yml`**: start ook `koken.yml` op `deploy/koken`. Anders krijgt Koken de
  beveiligingsupdates van het .NET-image niet.
- **`test.yml`**: hoeft vrijwel niet te wijzigen; `dotnet test` neemt de hele solution mee. Chromium
  wordt één keer geïnstalleerd en geldt voor beide E2E-projecten.
- **`dependabot.yml`**: een tweede `docker`-blok voor `/src/Koken`.

## De VPS

In [jipwijnia-vps](https://github.com/Garanas/jipwijnia-vps), als eigen pull request:

| Bestand | Wat |
|---|---|
| `compose.yaml` | Service `koken`, netwerk `koken` (ook bij Traefik), volume `koken-data`; dezelfde beperkingen als `dance`. |
| `koken-deploy.sh` | Als `dance-deploy.sh`, voor alleen deze service. |
| `stack-update.sh` | `koken` erbij in de uitzonderingen (`vault\|dance`). Anders werkt de wekelijkse update Koken buiten zijn eigen deploy om bij. |
| `dance-backup.sh` | Ook Koken inpakken, naar `/var/backups/koken`: de recepten staan nergens anders. |
| `setup.sh` | `koken-deploy` met sudo-regel, en de back-up. |
| `compose.local.yaml`, `.env.example`, `check.yml`, `README.md` | `koken.localhost`, `KOKEN_HOST`, `KOKEN_IMAGE`, `KOKEN_ADMIN_PASSWORD_HASH`, shellcheck, de stappen. |

De verwijzingen naar `Garanas/dansen` in die repository worden meteen `Garanas/jipwijnia-websites`.

Eerste keer, in deze volgorde:

1. DNS: `A` en `AAAA` voor `koken.jipwijnia.nl`.
2. `deploy/koken` één keer pushen. Het image bestaat dan; de deploy-stap faalt nog, dat hoort zo.
3. Het package `koken` op GHCR openbaar zetten. Doe dit vóór stap 5: een image dat niet op te halen is,
   laat `docker compose pull` voor de hele stack mislukken.
4. Op de server `setup.sh` opnieuw draaien, een wachtwoord-hash maken en `.env` aanvullen.
5. `compose.yaml` uitrollen.
6. De deploy-sleutel op de server en in het environment `koken`, en de workflow opnieuw starten.

## Gekozen

- De gedeelde code gaat vóór Koken (stap 1).
- `deploy/production` houdt zijn naam en rolt Dansen uit.

## Nog te kiezen

- **De startlabels, en één categorie per recept.** Zie het einde van het ontwerp.
