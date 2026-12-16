# Huisstijl: plan en besluiten

Alle sites van jipwijnia.nl zien eruit als familie. Wat ze delen staat op één plek, en een lokale site laat het zien.
Welk element of scherm je waarvoor gebruikt, staat in die site zelf: `dotnet watch --project src/Huisstijl`.

## Besluiten

- **Componenten staan in `src/Shared/Sites.Ui`**, de site die ze toont in `src/Huisstijl`.
- **Huisstijl is lokaal.** Geen server, geen image, geen adres.
- **De vault doet niet mee.** De indeling van zijn schermen was wel het voorbeeld voor de schermontwerpen.
- **De stijl van Dansen is het uitgangspunt** ("Licht en rustig").
- **Een fout is altijd rood**, en niet de accentkleur: anders is een fout op een groene site groen.

| Overal gelijk | Per site |
|---|---|
| Neutrale kleuren, en die voor fout, gelukt en let op | Vijf accentkleuren, licht en donker (`Styles/accent.css`) |
| Letters, groottes, ruimte, hoeken, breedtes | Logo en laadtekening |
| Alles onder Elementen en Schermen | Onderdelen die alleen die site heeft |

## Volgorde

1. **Gedaan:** `Sites.Ui`, met Dansen als eerste gebruiker van kleuren, letters en stijlen. Dansen ziet er hetzelfde uit.
2. **Gedaan:** Huisstijl, met alle elementen, schermontwerpen en tests.
3. **Koken** stapt over op `Sites.Ui`. Nu heeft het een eigen kopie van de stijl; het accent, met hetzelfde groen,
   staat al klaar in `Koken.Viewer/Styles/accent.css`.
4. **Dansen** gaat per pagina over op de gedeelde componenten. Nu heeft het nog eigen versies, met dezelfde opmaak.
5. **Gitaar en cv** beginnen met `Sites.Ui`. De kleur van gitaar in Huisstijl is een voorstel. **Deels gedaan:** de
   blog van het cv gebruikt de huisstijl (onder de eigen kop en voet van het cv, `src/Cv/AGENTS.md`); het cv en het
   gereedschap hebben nog hun eigen stijl, met dezelfde kleuren. Het blauw staat in `src/Cv/Cv.Server/Styles/accent.css`.

Nog niet gedeeld: de kaart met plekken en het uploaden van foto's. Die verhuizen als een tweede site ze nodig heeft.
