---
title: Zo schrijf je een post
date: 2026-12-16
summary: Een voorbeeld van alles wat een post kan, van een kop tot een stukje code van GitHub. Een concept, dus alleen op je eigen computer te zien.
draft: true
---

Een post is een Markdown-bestand in `Content/blog`. De naam van het bestand is het adres: dit bestand,
`zo-schrijf-je-een-post.md`, staat op `/blog/zo-schrijf-je-een-post`. Verander die naam niet meer als de post
eenmaal online staat.

## De kop

Bovenaan staat tussen twee regels `---` wat de lijst en zoekmachines lezen:

```yaml
title: Zo schrijf je een post
date: 2026-12-16
summary: Eén of twee zinnen over waar de post over gaat.
draft: true          # alleen op je eigen computer te zien
updated: 2026-12-20  # als je later nog iets verandert
```

De titel staat al bovenaan de pagina. Begin een hoofdstuk dus met `##`. Vanaf drie hoofdstukken staat er een
inhoudsopgave naast de tekst.

## Tekst

Gewone tekst, **vet**, *schuin*, `code`, [een link](https://commonmark.org/help/) en lijsten:

- een punt
- nog een punt
  - [x] een vinkje
  - [ ] nog niet

> Een citaat staat met een streep ervoor.

Wil je één alinea laten opvallen? Zet er `{.callout}` boven.

{.callout}
Dit is de ene alinea om te onthouden.

| Taal | Kleuren |
|------|---------|
| C#, JavaScript, TypeScript, JSON, XML, HTML, CSS, SQL, PowerShell, Python | ja |
| YAML, shell, Razor, Dockerfile | alleen de naam |

## Code

Zet de taal achter de drie backticks. De kleuren maakt de server; de knop kopieert de code.

```cs
public sealed record Post(string Slug, string Title, DateOnly Date)
{
    // Het adres van de post
    public string Path => $"blog/{Slug}";
}
```

## Code van GitHub

Klik op GitHub op het eerste regelnummer en met shift op het laatste, kies **Copy permalink** en zet de link in
een blok `github`. De link wijst naar één commit, dus de code verandert nooit. De server haalt hem op als hij
start; tot dan staat hier een link.

```github
https://github.com/Garanas/jipwijnia-websites/blob/4d41c38733e0a360f87fad3c5d03bdf7423369e0/src/Cv/Cv.Server/Program.cs#L30-L39
```

Een plaatje komt uit `wwwroot/images/blog`: `![Wat erop staat](images/blog/naam.webp)`.
