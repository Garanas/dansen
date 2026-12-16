# jipwijnia.nl

Mijn cv, de weg naar mijn andere sites, en handig gereedschap voor ontwikkelaars met bij elk stuk een
speelse uitleg. De server maakt elke pagina compleet op; er is geen database en geen beheerpagina.

## Je cv bijwerken

Alles wat op het cv staat, komt uit één bestand: [`Cv.Server/Content/cv.yaml`](Cv.Server/Content/cv.yaml). Bovenin staat
welke velden er zijn. Een functie toevoegen is dit:

```yaml
work:
  - title: Softwareontwikkelaar
    organisation: Bedrijf
    place: Amersfoort
    from: 2024-09          # zonder "to" staat er "heden"
    text: Wat je daar doet, in een zin of twee.
    tags: [C#, Blazor]
```

- `draft: true` maakt er een concept van: je ziet het alleen op je eigen computer.
- `earlier` is voor een eerdere periode bij dezelfde werkgever.
- Je foto is `Cv.Server/wwwroot/images/photo.webp` (480 × 560). Een andere foto? Vervang het bestand.
- Staat er een fout in het bestand, dan start de server niet en noemt hij elke fout, met de plek erbij. De tests
  merken dat al voordat er iets online gaat.

## Lokaal bekijken

```
dotnet watch --project src/Cv/Cv.Server
```

## Online zetten

```
git push origin main:deploy/home
```

Dat test, bouwt het image `ghcr.io/garanas/cv` en zet het op de VPS. De eerste keer is er meer nodig: de stappen staan
in de README van [jipwijnia-vps](https://github.com/Garanas/jipwijnia-vps).
