# Dansen

Mijn ervaringen met dansen. Ik leer salsa en bachata, en houd hier bij wat ik leer en meemaak: de
lessen, de feesten, de workshops en de avonden oefenen thuis. Elk pasje staat erbij als
bovenaanzicht van de dansvloer, tel voor tel, zodat ik (en wie meeleest) kan zien waar de voeten van
de leider en de volger heen gaan. Draait op [dansen.jipwijnia.nl](https://dansen.jipwijnia.nl).

Het is geen lesmethode voor iedereen, maar een persoonlijk dansdagboek met de pasjes als bewijs.

## Wat er op de site staat

| Pagina | Wat |
|---|---|
| `/` | De voorpagina: wie ik ben, drie deuren (dagboek, pasjes, lessen), mijn laatste momenten en de tip die het langst bleef hangen. |
| `/dagboek` | Alles op een tijdlijn: lessen, feesten, workshops en oefenen. Elk moment heeft een eigen pagina (`/dagboek/{slug}`) met het verhaal, een foto en de pasjes van die dag. |
| `/pasjes`, `/oefenen` | De pasjes die ik ken, en de vloer om ze af te spelen en mee te oefenen. |
| `/lessen` | Per cursus wat er in elke les aan bod kwam, met de tips van de docent. |
| `/plekken` | De dansscholen, zalen en cafés waar ik dans, op een kaart, met per plek wat ik er meemaakte. |
| `/muziek` | Nummers en playlists op YouTube, Spotify en Tidal om op te dansen, per dans en met mijn eigen labels. |
| `/uitleg`, `/editor` | Zo lees je de voetjes, en zo zet ik een pasje in elkaar. |
| `/beheer` | Waar ik het dagboek, de lessen, de plekken, de muziek en de kop van de voorpagina bijhoud (achter een wachtwoord). |

## Waar de inhoud staat

- **Pasjes, dansstijlen en combinaties** staan als YAML in [`src/Dansen/content/`](src/Dansen/content/README.md) en gaan
  via source control. Nieuwe pasjes maak ik in de editor op de site, die het bestand schrijft.
- **Het dagboek, de lessen, de tips, de plekken, de muziek en de kop van de voorpagina** staan in een SQLite-database op
  de server, de **foto's** in de map `photos/` ernaast. Iedereen kan ze lezen; alleen de beheerder
  past ze aan.
- **De kaart** is [Leaflet](https://leafletjs.com) (in `wwwroot/lib/leaflet`, BSD-2) met tegels van
  OpenStreetMap. Een adres zoeken bij een nieuwe plek gaat via Nominatim, vanuit de browser van de
  beheerder.

## Opbouw

Deze repository wordt de plek voor al mijn persoonlijke sites: elke site krijgt een eigen map in `src/` en
`tests/`, en een eigen image. Dansen is de eerste; Koken, met mijn recepten, is in aanbouw ([`src/Koken`](src/Koken/AGENTS.md)).
Mijn cv met handige tools voor ontwikkelaars, voor jipwijnia.nl zelf, staat in [`src/Cv`](src/Cv/README.md).

| Project | Wat het doet |
|---|---|
| `src/Dansen/DanceVisualiser.Choreography` | Het model, de YAML-lezer en -schrijver, de controle van pasjes en de engine die tellen omzet in bewegingen. Draait in de browser en op de server. |
| `src/Dansen/DanceVisualiser.Viewer` | De Blazor WebAssembly-app. `wwwroot/js/stage.js` tekent en speelt af; Tailwind CSS v4. |
| `src/Shared/` | Wat elke site nodig heeft en niet van Dansen is: aanmelden, beveiligingsheaders, foto's, de dagelijkse databasekopie, en de huisstijl (`Sites.Ui`). |
| `src/Huisstijl` | Laat de huisstijl zien: alle elementen en schermontwerpen, in de kleur van elke site. Alleen lokaal: `dotnet watch --project src/Huisstijl`. |
| `src/Dansen/DanceVisualiser.Server` | ASP.NET Core: serveert de app, `/api/catalog` (de pasjes), de API's voor lessen, dagboek, profiel en foto's, en het inloggen. |
| `tests/…` | MSTest: de engine en elk pasje, en de server van begin tot eind. |

## Lokaal draaien

```
dotnet tool restore
dotnet watch --project src/Dansen/DanceVisualiser.Server
```

In Development staan de database, de foto's en de sleutels in `src/Dansen/DanceVisualiser.Server/dev-data/`,
komen er voorbeeldlessen, verzonnen dagboekmomenten en een verzonnen profiel bij (alleen in een lege
tabel), en is het beheerderswachtwoord `oefenen-thuis`. Op productie begint alles leeg: daar vul ik
de echte inhoud in op `/beheer`.

De CSS bouw je opnieuw met de Tailwind CLI: eenmalig `tools/install-tailwind.ps1`, daarna doet de
build van de Viewer het zelf. Het gegenereerde `wwwroot/css/app.css` staat in git, zodat CI en
Docker de CLI niet nodig hebben.

```
dotnet test                                               # alle tests
dotnet ef migrations add <Naam> --project src/Dansen/DanceVisualiser.Server --output-dir Data/Migrations
```

## Beheerderswachtwoord

De server bewaart alleen een hash, in de instelling `Admin:PasswordHash` (op de VPS de
omgevingsvariabele `ADMIN__PASSWORDHASH`). Maak er een met:

```
dotnet run --project src/Dansen/DanceVisualiser.Server -- hash-password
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

De database en de foto's staan op het volume `/data` in de container; een nieuwe image laat ze
staan en voert bij het starten de migraties uit. Neem bij een back-up dus de hele map mee, niet
alleen `dansen.db`.
