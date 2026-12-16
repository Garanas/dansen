# Mijn websites

De persoonlijke sites van jipwijnia.nl, in één repository: elk een eigen app op een eigen adres,
met gedeelde code voor wat ze allemaal nodig hebben. Blazor en ASP.NET Core op .NET 10, per site één
Docker-image.

| Site | Wat | Stand | Meer |
|---|---|---|---|
| [dansen.jipwijnia.nl](https://dansen.jipwijnia.nl) | Mijn dansdagboek: lessen, feesten en workshops, met salsa- en bachatapasjes tel voor tel | Live | [`src/Dansen`](src/Dansen/README.md) |
| jipwijnia.nl | Mijn cv, de weg naar de andere sites, en tools voor ontwikkelaars met een speelse uitleg | Klaar, nog niet online | [`src/Cv`](src/Cv/README.md) |
| kokkerellen.jipwijnia.nl | Mijn recepten, en een boodschappenlijst die ook zonder bereik werkt | In aanbouw | [`src/Koken`](src/Koken/AGENTS.md) |
| gitaar.jipwijnia.nl | Gitaar leren spelen | Gepland | |

De server waar ze op draaien (Traefik, Docker Compose, de deploy-sleutels) staat in
[jipwijnia-vps](https://github.com/Garanas/jipwijnia-vps).

## Opbouw

| Map | Wat |
|---|---|
| `src/<Site>/` | De projecten van één site, met een eigen `Dockerfile` en een `README.md` of `AGENTS.md`. |
| `src/Shared/Sites.Server` | De serverkant die de sites delen: inloggen, beveiligingsheaders, foto's, de dagelijkse databasekopie, en de pagina's voor zoekmachines en linkvoorbeelden. |
| `src/Shared/Sites.Api` | Wat de app en de server van een site met elkaar uitwisselen: de gedeelde DTO's en routes. |
| `src/Shared/Sites.Ui` | De huisstijl: kleuren, letters, elementen en schermontwerpen. |
| `src/Huisstijl` | Een lokale app die de huisstijl laat zien, in de kleur van elke site. Komt niet online. |
| `tests/<Site>/` | De tests van een site: rekenwerk, server en de app in een echte browser. |
| `docs/<Site>/` | Ontwerpen en plannen. |
| `tools/` | De Tailwind CLI, voor alle sites. |

De packageversies (`Directory.Packages.props`) en de solution (`DanceVisualiser.slnx`, nog genoemd naar
de eerste site) zijn gedeeld. De afspraken voor wie aan de code werkt, mens of agent, staan in
[`AGENTS.md`](AGENTS.md).

## Lokaal draaien

Je hebt de .NET 10 SDK nodig. Een site start je met zijn serverproject:

```
dotnet tool restore
dotnet watch --project src/Dansen/DanceVisualiser.Server   # of src/Koken/Koken.Server, src/Cv/Cv.Server
dotnet watch --project src/Huisstijl                       # alle elementen en schermontwerpen
dotnet test                                                # alle tests van alle sites
```

De eerste keer downloaden de browsertests Chromium.

De CSS van Dansen en Kokkerellen bouw je opnieuw met de Tailwind CLI: eenmalig `tools/install-tailwind.ps1`, daarna doet de
build van de app het zelf. Het gegenereerde `wwwroot/css/app.css` staat in git, zodat CI en Docker de
CLI niet nodig hebben.

Een image bouw je altijd vanuit de root, want hij heeft ook de gedeelde code nodig:

```
docker build -f src/Dansen/Dockerfile -t dansen:local .
```

## Uitrollen

Een push naar `main` draait alleen de tests. Uitrollen is een aparte stap, per site met een eigen
branch:

| Site | Uitrollen | Image |
|---|---|---|
| Dansen | `git push origin main:deploy/dansen` | `ghcr.io/garanas/dansen` |
| Cv | `git push origin main:deploy/home` | `ghcr.io/garanas/cv` |

Dat test alles, bouwt de image en laat de VPS hem ophalen. De eerste keer is er ook op de VPS werk nodig; die
stappen staan in [jipwijnia-vps](https://github.com/Garanas/jipwijnia-vps). Elke maandag gebeurt hetzelfde vanzelf
(`rebuild.yml`), zodat beveiligingsupdates van .NET ook zonder codewijziging op de site komen. Een
wijziging in `src/Shared/` bereikt een site pas als die site wordt uitgerold.

## Een site toevoegen

1. De projecten in `src/<Site>/` en de tests in `tests/<Site>/`, allebei in de solution.
2. Een `Dockerfile` in `src/<Site>/`, gebouwd vanuit de root, die ook `src/Shared/` kopieert.
3. Een workflow met een eigen deploy-branch, een vaste imagenaam en een eigen environment dat alleen
   die branch toelaat. Neem de site ook op in `rebuild.yml` en `dependabot.yml`.
4. De service, het deployscript, de DNS en de back-up: zie *Adding a site* in
   [jipwijnia-vps](https://github.com/Garanas/jipwijnia-vps#adding-a-site).
5. De huisstijl uit `src/Shared/Sites.Ui`, met een eigen accentkleur; bekijk eerst in Huisstijl wat er al is.
6. Een regel in de tabellen hierboven.
