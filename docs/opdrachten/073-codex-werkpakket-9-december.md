# 073 - Werkpakket voor Codex (9 december)

Vervolg op opdracht 072. Werk van boven naar beneden af; is iets niet duidelijk genoeg om te
bouwen, noteer dat in het verslag en ga door met het volgende punt. Elk punt is een eigen commit.

## 1. Wizard-import afmaken (punt 14 uit opdracht 072)

De import-optie op het "Welkom"-scherm is al toegevoegd, maar de eigenlijke flow mist nog:
- **Catalogus uit releases**: in de eerste wizardstap een lijst tonen van beschikbare
  instellingenpakketten uit de releases van `strammermax/NZBstreamer` (in plaats van alleen een
  losse `test.json` te kunnen kiezen).
- **Preview vóór toepassen**: voordat de import echt wordt uitgevoerd, laten zien wat er precies
  teruggezet/overgeslagen wordt (settings, secrets, downloadmap, SABnzbd, plugin-ZIP's) — zoals
  Start dat ook al doet bij zijn eigen instellingenimport (zie `opdrachten/060-verslag.md` en de
  Start-referentie die daar genoemd wordt).
- **Plugin-doelenkeuze**: bij het importeren laten kiezen welke plugins daadwerkelijk
  mee-importeren/geactiveerd worden, in plaats van alles-of-niets.
- De **ondertekeningssleutel** voor een eventuele versleutelde export blijft een keuze van de
  eigenaar — bouw alleen de structuur (waar de sleutel straks in past), vul er zelf niets in.

Als een veilig preview-/selectiecontract niet in één keer haalbaar is, bouw het dan stapsgewijs
en beschrijf in het verslag precies welk deel wel/niet af is — geen halve importflow die data
kan beschadigen.

## 2. Bug uitzoeken: "De NZB kon niet worden opgehaald" bij Boeken (incidenteel)

Bij een Boeken-spot ("Computer Idee - 2026 alle HQ-versies") toonde het tabblad "Boeken" op de
detailpagina soms de melding "De NZB kon niet worden opgehaald.", en bij een volgende poging
werkte het gewoon. Zoek uit of dit een race condition, timeout, of cache-probleem is in het
ophalen/parsen van de NZB voor de inhoudsopgave, en of er een retry of duidelijkere foutmelding
nodig is.

## 3. Per-plugin eigen versies en releases

Nu zitten alle plugin-ZIP's als losse artefacten in de hoofdrelease (`dist/release/<datum>/`),
maar ze delen nog geen eigen onafhankelijk versienummer/releaseproces. Zet op dat elke plugin
(Boekenlezer, EmbyStreamer, JellyStreamer, KodiStreamer, Muziek, Ondertitels, PlexStreamer,
Sabnzbd, Trailer, Wensenlijst) zijn eigen versie bijhoudt (bijv. in het eigen `.csproj` of
pluginmanifest) en los van de hoofdrelease van NZBstreamer kan worden bijgewerkt/uitgebracht,
zodat een pluginfix niet per se een hele nieuwe NZBstreamer-release vereist. Kijk naar het
bestaande build/release-script (`release.ps1`, de workflow die plugin-ZIP's maakt) als
uitgangspunt en breid dat uit, in plaats van een compleet nieuw systeem te bouwen.

## Niet in dit werkpakket

- **"Cast en regie"-layoutbug** (titelpagina, `CastEnMeer.tsx`?): wacht nog op het ontbrekende
  screenshot van de eigenaar waarop te zien is wat er precies mis is — niet bouwen zonder dat.
- **Jellyfin-plugin (`JellyfinNZBReciever`)**: groot, los traject (nieuwe eigen repo, API-laag
  volledig herschrijven tegen NZBstreamer's eigen endpoints i.p.v. Start's `.strm`-model). Dit
  hoort niet in een dagelijks werkpakket; als de eigenaar hier een start mee wil maken, komt daar
  een eigen opdracht voor met een duidelijke eerste stap (bijv. alleen het pluginskelet opzetten).
- **WebView2-desktopexe**: bewust uitgesteld door de eigenaar (todo, "Later").
- Licentiecontrole (SmartAdmin/ApexCharts) en repo openbaar maken: juridische/eigenaarsbeslissing,
  geen bouwwerk.

## Testen

`npx tsc -b`, `npm run lint` (0 fouten) en `npm run build` moeten groen blijven in `web/`;
`dotnet test` moet groen blijven voor serverwijzigingen. Werk `docs/nog-te-doen.md` bij: vink een
punt af of verwijder het zodra het is opgelost, en noteer per punt kort wat er is gebouwd of
waarom niet in `docs/opdrachten/073-verslag.md`.

Zoals altijd: lokaal committen, niet pushen (Claude pusht).
