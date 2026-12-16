# Pasjes, dansstijlen en combinaties

De pasjes die ik leer, de dansstijlen en de combinaties staan in deze map, als YAML. (Mijn dagboek, lessen en tips staan niet hier maar in de database op de server.) De server leest en controleert het
bij het starten: een fout in een pasje houdt de server tegen, met elk probleem en het regelnummer.
De tests (`dotnet test`) doen dezelfde controle, dus een pull request met een kapot pasje valt op.

```
src/Dansen/content/
  dances.yaml                  dansstijlen: tempo, afstand, tellen zonder stap
  routines.yaml                vaste combinaties op de oefenpagina
  figures/<dans>/<id>.yaml     één pasje per bestand
```

## Een pasje toevoegen

1. Open **/editor** op de site (of `dotnet watch --project src/Dansen/DanceVisualiser.Server` lokaal).
2. Begin met een nieuw pasje of met een bestaand pasje. Kies een tel en de leider of de volger, en
   zet de voeten op de vloer: sleep een voet naar waar hij landt, het rondje ervoor om hem te
   draaien en het ruitje voor het evenwichtspunt. Wat de voet doet (stap, tik, op de bal, …) kies je
   ernaast. De teksten vul je eronder in.
3. Staat er "Het pasje klopt", download dan het bestand.
4. Zet het in `src/Dansen/content/figures/<dans>/<id>.yaml`, draai `dotnet test` en open een pull request.

Na het samenvoegen en een deploy staat het pasje op de site. Lessen verwijzen naar pasjes met hun
id, dus een id hernoemen breekt lessen die het pasje al gebruiken.

## Een dansstijl

In `dances.yaml`:

```yaml
dances:
  - id: salsa-la               # de naam van de map onder figures/; pasjes en lessen verwijzen ernaar
    slug: salsa                # het adres op de site: /salsa (optioneel; anders het id)
    name: Salsa LA
    bpm: 180                   # tellen per minuut op volle snelheid
    separation: 0.6            # meters tussen de partners in een gesloten houding
    slot: true                 # in een lijn gedanst: de vloer toont de slot (optioneel)
    marks: { 4: pauze, 8: pauze }   # tekst onder tellen zonder stap
    description: Eén of twee zinnen, bovenaan de pagina van de stijl.
```

Een slug heeft alleen kleine letters, cijfers en streepjes, is per dans anders en mag geen pagina
zijn die de site al heeft (`stijlen`, `dagboek`, `oefenen`, `muziek`, …). Een slug veranderen breekt
links naar die stijl; het id veranderen breekt pasjes en lessen.

## Coördinaten

- Afstanden in meters, vanuit de beginhouding van **die danser**: x naar rechts, y naar voren.
  Links staat in rust op `[-0.09, 0]`, rechts op `[0.09, 0]`.
- Hoeken in graden, met de klok mee en optellend: `-90` is een kwart linksom, `-360` een hele draai.
- De volger beschrijf je in zijn of haar eigen beginhouding, niet in die van de leider.

## Een pasje

```yaml
id: cross-body-lead            # klein, met streepjes; gelijk aan de bestandsnaam
name: Cross body lead
dance: salsa-la                # een id uit dances.yaml
level: beginner                # beginner, gemiddeld of gevorderd
sketch: true                   # nog niet nagekeken door een docent (optioneel)
spread: 0.035                  # menselijke variatie: straal in meters bij 100% (optioneel)
summary: Eén of twee zinnen voor het overzicht.
transcript:                    # de uitleg, in alinea's met een kopje
  - heading: Tel 1 en 2
    text: Beide beginnen als de basis.

lead:                          # de tellen 1 tot 8; tellen zonder iets laat je weg
  - count: 1
    left: { to: [-0.09, 0.22] }                  # links voor
  - count: 2
    right: replace                               # gewicht terug op rechts
  - count: 3
    left: { to: [0.2, -0.15], angle: -90, via: [-0.1, -0.25] }
    right: { pivot: -90 }
    say: "links achter, ¼ draai linksom"         # eigen tekst; anders schrijft de site er een

follow: opposite               # spiegelbeeld van de leider (de standaard)
```

`lead` en `follow` zijn elk:

- een lijst met tellen;
- `opposite` (alleen `follow`): de andere voet, voor wordt achter, links wordt rechts;
- de id van een ander pasje van dezelfde dans: dezelfde tellen als die rol daar
  (`lead: basisstap`).

### Wat een voet op een tel doet

| Schrijfwijze | Betekenis |
|---|---|
| `{ to: [x, y] }` | Stap: de voet landt op de tel en neemt het gewicht. |
| `{ to: [x, y], half: true }` | Stap op de bal van de voet: zonder gewicht. |
| `{ tap: [x, y] }` | Tik: de voet raakt de vloer zonder gewicht (standaard op de bal; `half: false` voor een platte tik). |
| `angle: -90` | Bij een stap of tik: de hoek waarop de voet landt. |
| `via: [x, y]` | Bij een stap of tik: een punt waar de voet in een boog langs gaat. |
| `replace` | De voet blijft staan en het gewicht gaat er weer op terug. |
| `half` | De hiel gaat omhoog: de voet staat op de bal. Droeg hij het gewicht, dan gaat dat naar de andere voet. |
| `{ pivot: -180 }` | Draai op de voet naar die hoek; het gewicht blijft waar het is. |

### Evenwicht, heupen en tekst per tel

```yaml
  - count: 2
    left: { to: [-0.09, -0.1] }
    balance: [0, -0.32]        # het evenwichtspunt vast achter de hielen (een contrabalans)
  - count: 5
    balance: auto              # weer boven het gewicht
    hip: [0.06, 0]             # heupaccent: het evenwichtspunt zwaait even zo ver uit
    say: terug naar boven je voeten
```

Zonder `balance` volgt het evenwichtspunt het gewicht.

## dances.yaml

```yaml
dances:
  - id: salsa-la
    name: Salsa LA
    bpm: 180                   # tellen per minuut op volle snelheid
    separation: 0.6            # meters tussen de partners in gesloten houding
    slot: true                 # in een lijn gedanst: de vloer toont de lijn (optioneel)
    marks: { 4: pauze, 8: pauze }   # tekst onder tellen zonder stap
    description: Korte tekst voor de pasjespagina.
```

## routines.yaml

```yaml
routines:
  - id: salsa-basis-draai-cbl
    name: "Salsa: basis, rechtsdraai, cross body lead"
    dance: salsa-la
    description: Korte tekst.
    items:
      - { figure: basisstap, repeat: 2 }   # repeat: 1 tot 16, standaard 1
      - { figure: rechtsdraai }
```

## Wat de controle afwijst

Onbekende sleutels (een tikfout valt dus op), een id dat niet bij de bestandsnaam past, een
ontbrekende samenvatting of uitleg, tellen buiten 1 tot 8 of dubbel, een stap zonder `to`, een
draai zonder hoek, coördinaten verder dan 2,5 meter, een verwijzing naar een pasje dat niet bestaat
of naar zichzelf, en combinaties met pasjes uit een andere dans.
