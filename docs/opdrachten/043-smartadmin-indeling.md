# Opdracht 043 — SmartAdmin-opzet met de indeling van Start (Claude, na 042)

Besluit eigenaar 2026-12-07. Voorbeeld: SmartAdmin "Control Center" (template gekocht; bron in `HTML-template/`,
buiten git) en de indeling van Start. Geen code of teksten van Start overnemen.

**Schil (SmartAdmin)**
- Links het paarse menu over de volle hoogte: logo, filterveld, kopjes en items.
- Boven een lichte balk met inklapknop; inhoud in `div.app-content`; voettekst onderaan.
- Licht als standaard, donker via de maanknop (keuze onthouden).

**Indeling (zoals Start)**
- Menu: categorieën met aantal nieuwe spots (`GET /api/spots/aantallen`), daaronder Bibliotheek, Downloads,
  Overzicht, Plugins, Instellingen. De losse categoriekolom in de inhoud vervalt.
- Bovenbalk: breed zoekveld met knop, rechts de acties als pictogrammen (sorteren, zoekveld, filters, bewaard,
  NZB openen, serverstatus, thema, instellingen).
- Tweede balk: "Laatste 24 uur" per categorie en de actiefste spotters.
- Inhoud: posterwand over de volle breedte (7 naast elkaar op 1920px); op de kaart grootte, datum, titel, spotter,
  waardering en knoppen voor ster, SABnzbd en NZB.

Volgorde: schil → spotlijst → spotdetail → instellingen → overige. Per stap screenshot op 1440px en 390px aan de
eigenaar laten zien; geen screenshots met spotinhoud committen.

## Aanvulling eigenaar (7 december 2026)

- Instellingen en Plugins zijn uitklapmenu's links; onder Plugins staan de geïnstalleerde plugins. **Gedaan.**
- De categorieën staan in het linkermenu in plaats van in een eigen kolom. **Gedaan** (aantallen nog niet).
- Alle knoppen uit de bovenbalk van Start moeten terugkomen, in de stijl van SmartAdmin. Alleen de werking als
  voorbeeld nemen, geen code of opmaak van Start.

| Knop | Wat het doet | Bij ons nu |
|---|---|---|
| Sorteren | datum, titel, omvang, afzender, cijfer | keuzelijst op het spotscherm → naar de bovenbalk |
| Zoeken op | titel, acteur, spotter, jaar | keuzelijst op het spotscherm → naar de bovenbalk; **acteur ontbreekt** |
| Favoriete spotters | lijst met gevolgde spotters, "NEW" | **ontbreekt** |
| Persoonlijk filter | eigen filterprofielen | **ontbreekt** |
| Geavanceerde filters | filterpaneel openen | subfilters op het spotscherm → knop in de bovenbalk |
| Watchlist | bewaarde spots | knop op het spotscherm → naar de bovenbalk |
| Ranglijst | top spotters | **scherm ontbreekt**; server heeft `/api/spots/aantallen` |
| Weergave | staand, liggend, auto, lijst en formaten | alleen kaarten of lijst (Instellingen → Weergave) |
| Thema | kleurthema kiezen | donker/licht van SmartAdmin; **eerst onze schermen licht maken** |
| Kaarteffecten | effect bij aanwijzen van een kaart | **ontbreekt** |
| Instellingen | | aanwezig |
| Help | uitleg en sneltoetsen | sneltoetshulp aanwezig |
| Verversen (zandloper tijdens ophalen) | nieuwe spots ophalen | knop op het spotscherm → naar de bovenbalk |

De eigenaar stuurde ook beelden van het gebruikersmenu, de meldingen en de App Builder van de template; of die
erbij moeten, is nog niet besloten.

## Detailpagina (voorbeeld eigenaar: de profielpagina van SmartAdmin)

- Gekleurde band met daaroverheen een kopkaart: poster links (op de plek van de profielfoto), titel, ondertitel
  (jaar, speelduur, cijfer), labels (formaat, bron, taal, genre) en rechts de knoppen (afspelen, bewaren, NZB, SABnzbd).
- Tabbladen onder de kop (bijvoorbeeld Over, Versies, Bestanden, Reacties).
- Daaronder twee kolommen met kaarten: breed links de beschrijving en reacties, smal rechts de gegevens en spotter.
- De bestaande onderdelen van `SpotDetail` behouden; alleen de indeling verandert.

## Voorbeeldpagina's uit de template

Basisadres: `https://getwebora.com/smartadmin/html/`. Ook lokaal in `HTML-template/` (niet in git).

| Voor | Voorbeeld | Stand |
|---|---|---|
| Detailpagina | `profile.html` | door eigenaar gekozen |
| Blokken op de schermen (inklapbaar, volledig scherm) | `ui-panels.html` | door eigenaar genoemd |
| Vensters (bevestigen, sneltoetshulp, NZB openen) | `ui-modal.html` | door eigenaar gekozen |
| Diavoorstelling (voorstel: nieuwste films bovenaan, of beelden op de detailpagina) | `ui-carousels.html` | door eigenaar genoemd; plek nog kiezen |
| Overzicht | `dashboard-control-center.html` | voorstel |
| Reacties bij een spot | `forum-discussion.html` | voorstel |
| Instellingen en plugins | `forms-*.html` | voorstel |
