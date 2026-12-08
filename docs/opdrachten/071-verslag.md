# Verslag opdracht 071

## 1. Bureaubladmeldingen-schakelaars

Uitzetten bewaart de uitstand direct zonder toestemming. Inschakelen roept de browsertoestemming direct vanuit de klik-handler aan en bewaart de voorkeur pas na toestemming.

Controle: `NotificationDropdown.test.tsx` — 2 tests geslaagd.

## 2. Cast en regie

Niet reproduceerbaar met de huidige bronnen: het genoemde eigenaarsscreenshot is niet aanwezig in de workspace. CastEnMeer.tsx gebruikt de gedeelde ComponentCard; de cast-rij scrolt horizontaal en wordt alleen in de smalle posterkolom gewrapt. Zonder screenshot of reproduceerbare viewport-maten is er geen aantoonbare fout om veilig te corrigeren. Open gelaten; verdergegaan naar punt 3.

## 3. Paneelvolgorde

ComponentCard-panelen zijn nu binnen hun bestaande paneelcontainer versleepbaar via de titelbalk. De volgorde wordt per route en container in lokale opslag bewaard; de detailpagina houdt zijn bestaande multi-kolomsortering. Test: paneelVolgorde.test.ts (herstelvolgorde); npx tsc -b, 3 gerichte tests en ESLint zonder fouten geslaagd.

## 4. Witruimte poster/reacties

Een lege Card.Footer onder de poster kreeg standaard Bootstrap-padding en vormde een lege strook. Die footer wordt nu verborgen zolang hij geen badges bevat; badges blijven zichtbaar zodra ze binnenkomen. CSS-gericht, handmatige screenshotcontrole volgt nog.

## 5. Tijdelijke fout bij NZB ophalen

De NZB-query voor bestanden, boeken, muziek en afleveringen herhaalt netwerkfouten, HTTP 408/429 en 5xx maximaal twee keer met oplopende wachttijd; permanente 4xx-fouten stoppen meteen. Er was geen concrete release beschikbaar om de incidentele melding te reproduceren. `nzbRetry.test.ts` (2 tests) en `npx tsc -b` slagen.

## 6. Handmatig spots verversen

De bovenbalk heeft nu het icoon met tooltip `Verversen & Nieuwe spots ophalen`. Het start `/api/spots/sync`, draait tijdens de aanvraag en maakt spots, status en belmenu-cache ongeldig; foutmelding staat als toegankelijk statusbericht. Eén componenttest en `npx tsc -b` slagen.

## 7. Usenet-volledigheidscontrole optioneel

Instellingen → Weergave → Detailpagina bevat nu `Usenet-beschikbaarheid tonen`, standaard uit. De detailpagina verbergt dan ook het automatische ophalen; inschakelen toont `Compleet · 100%` en `Nu controleren`. Eén componenttest en `npx tsc -b` slagen.

## 8. Paneelknoppen instelbaar

Instellingen → Weergave → Paneelknoppen beheert beide acties. Minimaliseren staat standaard aan; volledig scherm standaard uit. `ComponentCard` reageert direct op voorkeurwijzigingen. Componenttest en `npx tsc -b` slagen.

## 9. Speler-laadschermtransparantie

Instellingen → Speler heeft nu een transparantieschuif van 0–85%, standaard 45%. Het laadscherm gebruikt de ingestelde dekking voor de achtergrondlaag; de tekst blijft volledig leesbaar. Twee opslagtests en `npx tsc -b` slagen.

## 10. Bibliotheekinstelling als popover

De ontbrekende-bibliotheekmelding zweeft nu boven de knop, heeft een sluitknop en linkt naar Instellingen → Bibliotheek. Geen inline tekst meer die de knoppenrij uitrekt. Componenttest en `npx tsc -b` slagen.

## 13. Centrale blacklist

Nieuwe instellingen krijgen standaard `https://spotlist.store/spotnet/blacklist.xml`. De server probeert de lijst 30 seconden na startup bij te werken en daarna dagelijks; de handmatige knop blijft beschikbaar. Lege URL blijft een expliciete uitschakeling. `InstellingenTests` (25 tests) geslaagd.

## 14. Omschrijving in de spotslijst

TMDB-zoekresultaten worden serverzijdig in de bestaande SQLite-cache opgeslagen per genormaliseerde titel/jaar en taal. De spotslijst doet al één batch-aanroep voor maximaal 50 zichtbare spots; die respons bevatte het TMDB-overzicht al. De tabel toont dit nu onder de titel, afgekapt tot enkele regels; er komen geen extra TMDB-aanroepen bij. SpotTabel-componenttest toegevoegd.

## Logo

De ruimte tussen het afspeelicoon en NZBstreamer is vergroot van `gap-2` naar `gap-3`.

## Eerste-keer-wizard

De wizard heeft een eigen kaart, merkregel, stapvoortgang en een subtiele bewegende kleurachtergrond. De animatie respecteert `prefers-reduced-motion`; de zeven wizardstappen en opslagacties zijn intact. ESLint en `npm run build` slagen.

## 11. Thema's

Zeven eigen kleurvarianten toegevoegd met de gevraagde namen: Smart Default, Dark Elegance, Ultra Light, Google Skin, PixelSmash, Glass en MaterialDesign. De bestanden bevatten alleen kleine project-eigen CSS-kleuroverrides; er is geen SmartAdmin-template gekopieerd. ESLint en `npm run build` slagen.

Thema's corrigendum: de zeven nieuwe skins hebben expliciete passende overrides voor zowel de lichte als de donkere modus; de gekozen modus blijft leidend.

## 12. Map op de server kiezen

Bibliotheekinstellingen en de wizard laten nu zowel vrij typen als Bladeren toe. De nieuwe serverroute toont alleen mapnamen, slaat reparse points over en valt onder dezelfde instellingenbeheerrechten; start met schijf-/rootmappen. Gerichte servertest (25 tests) en mapkiezercomponenttest slagen.

## Browseropslag zonder beschikbaar localStorage

De volledige webtest ontdekte dat de laadschermvoorkeur in een browser zonder opslag de speler kon laten crashen. Lezen valt nu terug op 45% en schrijven faalt veilig stil; een regressiontest is toegevoegd.

## Eindcontrole en resterende praktijktests

De volledige websuite slaagt (71 tests), `npm run lint` heeft 0 fouten, `npm run build` slaagt en `dotnet test` slaagt (490 tests). De bestaande tien thema's zijn behouden naast de zeven nieuwe varianten.

Nog niet reproduceerbaar vanaf deze werkplek: punt 2 (het eigenaarsscreenshot ontbreekt), de boek-NZB-storing zonder de genoemde concrete release, en volledig afspelen van een echte release zonder newsservergegevens. De `nep.ts`-gegevens horen bij een oudere, niet meer gebruikte API-laag en `InrichtingTestBestand` kan instellingen en secrets importeren maar maakt geen testspots of afspeelbare NZB. LXC/Proxmox, zelfstandige Linux/arm64 en echte Jellyfin/Emby/Kodi/Plex-integratie vragen doelomgevingen. MSI-werk blijft gepauzeerd.

## Volledige lokale browserrooktest

`deploy/browser-smoke.mjs` doorloopt nu de eerste-startwizard, opent een geïntercepteerde testfilmspot en navigeert via Afspelen naar de webspeler. AOT-publish toonde dat `/api/health` eerst crashte omdat `SteamSleutelWijziging` niet in de JSON-sourcegenerator stond; registratie toegevoegd en OpenAPI-test uitgebreid. De nieuwe Windows x64 AOT-build start, `/api/health` antwoordt en de rooktest slaagt tot de speler (er wordt geen echte video van Usenet gestreamd). `dotnet test`: 490 geslaagd.

De browserrooktest verwijdert na afloop zijn unieke data- en browserprofielen uit de tijdelijke map; eenmalige setupcodes blijven daardoor niet liggen.
