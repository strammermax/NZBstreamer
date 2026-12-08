# 070 - Wensenlijst: zelfde weergave als de spots, en een beschrijvingstekst in de lijst

## Besluit eigenaar (8 december)
Twee losse verbeterpunten aan de wensenlijst-pagina (`web/src/views/wensen/index.tsx`):

1. De wensenlijst ("Op je lijst") moet dezelfde kaarten/lijst-weergave krijgen als de spots-pagina, niet de
   huidige eigen, sobere `ListGroup`.
2. In een lijstweergave is een stukje beschrijvingstekst bij elk item handig (zoals de spots-zoekresultaten
   onder "Niet gevonden wat je zocht?" dat al tonen via `Treffers.tsx`).

## 1. Zelfde weergave als de spots

Referentie: `web/src/views/spots/index.tsx` (de pagina met de toggle tussen kaarten en lijst,
`weergave.indeling` uit `web/src/views/spots/filterState/weergaveInstellingen.ts`), met
`web/src/views/spots/SpotKaart.tsx` (kaartweergave) en `SpotTabel.tsx` (lijstweergave, het tweede
schermvoorbeeld dat de eigenaar liet zien: Titel/Cijfer/Grootte/Spotter/Datum-kolommen met Afspelen/DDL/NZB/ster-
knoppen).

Voor de wensenlijst is de data anders (`Wens`-items, geen `messageId`/`spotterId`/NZB-acties), dus geen 1:1
hergebruik van `SpotKaart`/`SpotTabel` zelf, wel exact hetzelfde **patroon**:
- Een `indeling`-toggle (kaarten/lijst) zoals `FilterBalk` die al heeft voor de spots-pagina; voorkeur mag in
  dezelfde `localStorage`-sleutel (`WEERGAVE_SLEUTEL`) of een eigen sleutel voor de wensenlijst, maakt niet uit,
  als het maar onthouden wordt tussen bezoeken.
- **Kaartweergave**: een nieuwe `WensKaart.tsx`, visueel in dezelfde stijl als `SpotKaart` (poster als
  achtergrond met `Card.ImgOverlay`, titel onderaan, badges rechtsboven), met voor een wens passende badges/
  knoppen in plaats van de spot-specifieke:
  - Badge: Film/Serie (zoals nu al met `Badge bg="secondary"`), eventueel jaar.
  - Badge/kleur voor status: "gezocht" (warning) of "gevonden" (success).
  - Bij `status === 'gevonden' && spot`: knop "Gevonden" (link naar `/detail/:spot`) en de upgrade-knoppen die nu
    al in `index.tsx` staan (minimumresolutie-select + "Hogere versie zoeken" + voortgang).
  - Altijd: knop "Verwijderen" (met dezelfde `window.confirm` als nu).
  - Zonder poster: zelfde soort lege-poster-placeholder als `SpotKaart` (`spotkaart-leeg`/icoon), niet zomaar een
    kale witruimte.
- **Lijstweergave**: een nieuwe `WensTabel.tsx` (of de bestaande `ListGroup`-opmaak verbouwen tot een tabel zoals
  `SpotTabel`), met kolommen zoals Titel/Soort/Status/Toegevoegd en dezelfde rij-acties als in de kaartweergave.
  Zie punt 2 hieronder voor de beschrijvingstekst daarin.
- De grid/kaartenlayout (`className="spotwand"`/CSS-grid) mag hergebruikt worden uit `web/src/styles` als die
  daar generiek genoeg staat; anders een vergelijkbare eigen CSS-regel toevoegen, niet de spots-specifieke klasse
  zomaar overnemen als die spot-only aannames bevat.

## 2. Beschrijvingstekst in de lijst

De server slaat de TMDB-omschrijving al op bij het toevoegen van een wens (`src/Plugins/Wensenlijst/
WensenOpslag.cs`, kolom `omschrijving`, record `Wens.Omschrijving`), maar dat veld heeft `[property: JsonIgnore]`
staan (`WensenOpslag.cs` regel 7) en wordt dus niet meegestuurd door `GET /api/plugin/wensenlijst/wensen`
(`src/Plugins/Wensenlijst/Program.cs` regel 39, `opslag.Lijst(...)` direct geserialiseerd).

Nodig:
- Verwijder `[property: JsonIgnore]` van `Omschrijving` op het `Wens`-record (of maak een aparte lijst-DTO die het
  veld wél meeneemt, als er een reden is om het ergens anders bewust weg te laten — dan die reden in het verslag
  noteren).
- Werk het `WensenJson`-serialisatiecontext bij als dat nodig is voor het nieuwe/gewijzigde veld.
- Web: voeg `omschrijving: string | null` toe aan het `Wens`-type in `web/src/views/wensen/index.tsx` en toon het
  (ingekort, zoals `Treffers.tsx` doet met `<div className="small">{t.omschrijving}</div>`) in de lijstweergave
  van punt 1. In de kaartweergave is een korte omschrijving niet verplicht (daar is weinig ruimte); een
  `title`-attribuut met de volledige tekst op de kaart mag wel.

## Testen
- Web: tests voor `WensKaart`/de nieuwe lijstcomponent (poster/geen-poster, status gezocht/gevonden, knoppen),
  en een test dat de omschrijving in de lijstweergave verschijnt.
- Server: test dat `GET /wensen` de omschrijving nu meestuurt.
- `npm run lint`, `npm run build`, `npm test`, `dotnet test` moeten groen blijven.
