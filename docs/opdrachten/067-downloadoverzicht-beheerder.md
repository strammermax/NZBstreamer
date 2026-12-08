# 067 - Downloadoverzicht alleen voor beheerders

## Besluit eigenaar (8 december)
Ja: het downloadoverzicht (wat er op de server staat gedownload, van alle gebruikers) is alleen voor beheerders.
Bij één gebruiker verandert er niets.

## Waarom
Bij meerdere gebruikers laat het overzicht nu zien wat er op de server is gedownload, ongeacht wie het heeft
aangevraagd. Dat is een privacylek tussen gebruikers.

## Wat wel gedeeld blijft
Alleen het **overzicht** (`GET /api/download`, de lijst van alles) wordt beheerder-only. Het aanvragen, volgen en
ophalen van een eigen download (`/api/download/{id}`, `/download/{id}/bestanden`, enzovoort) blijft voor iedereen
werken zoals nu: dat heeft elke gebruiker nodig voor DDL en afspelen.

## Techniek (server)
`src/NZBstreamer.Server/Program.cs`, de middleware rond regel 165-184 (`gebruikerRoute`/`gedeeld`). `/api/download`
valt nu onder `gedeeld` (prefix-match raakt alles eronder). Voeg een aparte voorwaarde toe die alleen het kale
overzicht-GET (`pad == "/api/download"` met `HttpMethods.IsGet`) bij `gebruikerRoute` indeelt, vóór de algemene
`gedeeld`-prefixmatch, zodat de rest van `/api/download/...` gewoon gedeeld blijft.

## Techniek (webclient)
`web/src/views/downloads/index.tsx` en het menu-item "Downloaded" in `web/src/layouts/components/data.ts`:
verbergen voor niet-beheerders als accounts aan staan (zelfde patroon als het bestaande "Gebruikers"-menu-item).
Direct een 403 van de server moet ook netjes worden opgevangen (iemand kan er met een bestaand tabblad nog
inkomen na een rolwijziging).

## Testen
- Servertest: niet-beheerder krijgt 403 op `GET /api/download`, maar krijgt nog gewoon toegang tot een eigen
  lopende download via `/api/download/{id}`.
- Webtest: menu-item en route zijn verborgen voor een gewone gebruiker, zichtbaar voor een beheerder.
