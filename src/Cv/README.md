# jipwijnia.nl

Mijn cv, de weg naar mijn hobby's, een blog, en handig gereedschap voor ontwikkelaars met bij elk stuk een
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

## Een blogpost schrijven

Elke post is een bestand in [`Cv.Server/Content/blog`](Cv.Server/Content/blog). De naam van het bestand is het
adres: `mijn-eerste-post.md` komt op `/blog/mijn-eerste-post`. Verander die naam niet meer als de post online staat.
Er staat een voorbeeld dat alles laat zien wat kan: `zo-schrijf-je-een-post.md` (een concept, dus alleen lokaal).

````markdown
---
title: Mijn eerste post
date: 2026-12-16
summary: Eén of twee zinnen voor de lijst en voor zoekmachines.
draft: true            # alleen op je eigen computer; haal weg om te publiceren
---

Een inleiding, en dan hoofdstukken met ##. Vanaf drie hoofdstukken komt er een inhoudsopgave naast.

```cs
var groet = "hallo";   // de taal achter de backticks geeft de kleuren
```

```github
https://github.com/Garanas/jipwijnia-websites/blob/<commit>/src/Cv/Cv.Server/Program.cs#L30-L39
```
````

- **Code van GitHub:** klik op GitHub op een regelnummer (met shift op de laatste regel), kies **Copy permalink** en
  zet de link in een blok `github`. De link wijst naar één commit, dus de code verandert nooit; de server haalt hem op
  en toont hem met regelnummers en kleuren. Lukt dat (even) niet, dan staat er een link naar GitHub.
- Een tekst met een dubbele punt erin zet je in de kop tussen aanhalingstekens.
- Een plaatje zet je in `Cv.Server/wwwroot/images/blog/` en gebruik je met `![Wat erop staat](images/blog/naam.webp)`.
- `{.callout}` boven een alinea laat die opvallen.
- Een fout in een post (een onbekend veld, een datum die niet klopt, een link naar een branch in plaats van een
  commit) laat de server niet starten, met het bestand en de regel erbij. De tests merken dat al eerder.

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
