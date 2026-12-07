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
