# Opdracht 054 — Plugin "PDF / CBR-lezer" (Codex, na 048)

Boeken (PDF) en strips (CBR) lezen in de browser, zoals onze eigen Start-plugin
`D:\Project\Start-plugin\src\Start\Start\Plugins\pdfcbrlezer`. Die is van onszelf en mag 1-op-1 als voorbeeld dienen;
niets uit de rest van Start overnemen.

## Werkwijze

Alleen `src/`, `tests/`, `docs/` en `plugins.ps1`, **niet** `web/` (leesscherm en knop **Lezen** maakt Claude). Geen
`git add -A`, `stash`, `clean` of `reset`; lokaal committen, niet pushen. Native AOT: alles registreren, server en
plugin echt starten.

## Plugin `src/Plugins/Boekenlezer` (id `boekenlezer`)

Werkt op een afgeronde eigen download (`?alles=true`, opdracht 049). Ontbreekt er iets in de kern-API om de
bestanden van een download te lezen, voeg dat daar toe.

- Lijst: alle `.pdf`, `.cbr` en `.cbz` in de download, natuurlijk gesorteerd (2 vóór 10), `sample` overslaan:
  `{ boeken: [{ id, naam, soort, bytes }] }`.
- Info per boek: naam, soort, bytes en bij strips het aantal pagina's.
- PDF: het bestand met `Content-Type: application/pdf`, Range, `nosniff`, en alleen in te sluiten door de eigen site
  (`frame-ancestors 'self'`). Controleer dat het bestand met `%PDF-` begint.
- Strips: één pagina per verzoek (jpg, png, webp), natuurlijk gesorteerd; controleer de bestandskop; hooguit 24 MB per
  pagina, tijdslimiet op het uitpakken, versleutelde en dubbele namen overslaan.
- Tellen vóór het downloaden (optioneel veld): hoeveel boeken er in een release zitten, `null` als dat niet te zien is.
- Geen paden van de server in antwoorden; alleen kiezen op id, niets buiten de downloadmap.

Geef in het verslag de routes en antwoordvormen. Instelling: knop Lezen aan/uit.

## Klaar wanneer

Tests voor: pdf, cbr en cbz, volgorde van pagina's en boeken, nep-pdf en nep-afbeelding geweigerd, te grote pagina,
onbekend id (404), download nog niet klaar, en dat een gewone gebruiker mag lezen maar niet buiten de download kan.
