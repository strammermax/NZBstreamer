# Opdracht 042 — opmaak rechttrekken

Gezien op `docs/op038-detail-desktop.png`, `op038-detail-mobiel.png`, `fase9-038-mobiel.png` en de instellingenpagina.
Controleer eerst of het punt nog bestaat.

**Spotdetail**
1. Actieknoppen op één rij met gelijke hoogte, links uitgelijnd met de poster ("Afspelen" is nu een hoog blok en de
   rij zweeft in het midden). Eén hoofdknop (Afspelen); de rest rustiger.
2. Titel niet afkappen op desktop: over twee regels, met leesbare naam (filmtitel + jaar als die bekend is).
3. Spotnet-codes (A9, B4, D11…) niet als losse chips: toon de betekenis (formaat, bron, taal, genre) of verberg ze.
4. Lange beschrijving inkorten met "Meer tonen".

**Algemeen**
5. Bovenbalk: tandwiel en `?` staan niet op dezelfde hoogte.
6. Zijbalk loopt op lange pagina's niet door tot onderaan.
7. Eén knopstijl en vaste tussenruimtes op alle schermen (nu door elkaar: oranje, omlijnd, donker).

**Instellingen**
8. Tabbladen als verticale lijst (desktop) of keuzemenu (mobiel) in plaats van twee rijen grote knoppen.
9. Tabbladen met "Komt later" weghalen.
10. Aankruisvakjes naast hun label; formulieren compacter.

**Mobiel (390px)**
11. De categorielijst vult het hele scherm: maak er een horizontale rij of uitklapmenu van, zodat spots meteen zichtbaar zijn.

Gebruik de SmartAdmin-onderdelen (zie `docs/smartadmin-integratie.md`) in plaats van eigen CSS waar dat kan.
Samen met 041 (subfilters) af te stemmen.

Klaar als: voor en na bekeken op 1440px en 390px met een draaiende server, en `pwsh build.ps1 -Snel` groen.
Screenshots niet committen als er spotinhoud op staat. Alleen `web/` en `docs/`; lokaal committen, niet pushen.

**Status: implementatie klaar; visuele controle open.** Spotdetail, knophoogtes, titels, codechips en lange beschrijvingen zijn aangepast; instellingen en mobiele categorieën zijn compacter gemaakt. `pwsh build.ps1 -Snel` is groen (355 NUnit-tests, 148 webtests, productiebuild). De bestaande screenshots zijn bekeken; een nieuwe controle met draaiende server moet nog plaatsvinden.
