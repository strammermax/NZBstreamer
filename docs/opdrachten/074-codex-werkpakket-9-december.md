# 074 - Werkpakket voor Codex (9 december)

Vervolg op opdracht 072/073. Werk van boven naar beneden af; is iets niet duidelijk genoeg om te
bouwen, noteer dat in het verslag en ga door met het volgende punt. Elk punt is een eigen commit.

## 1. Vergeten werk in `D:\Project\nzbs-check` beoordelen

Er staat een losse git-worktree op `D:\Project\nzbs-check`, uitgecheckt op een oude commit
(`0fca308`, al een voorouder van `main`) met niet-gecommitte wijzigingen in:
- `src/NZBstreamer.Core/Plugins/PluginBeheer.cs` (een `logFout`-callback toegevoegd voor
  gestructureerde foutlogging van plugins)
- `src/NZBstreamer.Core/Downloaden/DownloadBeheer.cs`
- `src/NZBstreamer.Core/Nntp/Snelheidstest.cs`
- `src/NZBstreamer.Server/Program.cs`
- `src/NZBstreamer.Server/VerbruikOpslag.cs`
- een nieuwe test `tests/NZBstreamer.Tests/DownloadApiTests.cs`

Dit lijkt een afgebroken/vergeten sessie (niet van vandaag). Bekijk of dit nog bruikbaar werk is:
- Zo ja: port de wijzigingen (als diff of handmatig) naar de huidige `main`-stand in
  `D:\Project\NZBstreamer`, zorg dat alles weer compileert en test, en commit het daar normaal.
- Zo nee (achterhaald, overlapt al met iets anders, of niet meer relevant): zeg dat duidelijk in
  het verslag, zodat de map daarna veilig verwijderd kan worden.
- Verwijder of wijzig de map `D:\Project\nzbs-check` zelf niet — dat ruimt de eigenaar/Claude op
  zodra duidelijk is wat ermee moet gebeuren.

## 2. Klein punt: .exe-bestandenfilter

Uit de (deels verouderde) `funct-verschillend.md`-inventarisatie: Start kan spots met
`.exe`-bijlagen uit de resultaten filteren, NZBstreamer nog niet. Voeg een vergelijkbare
instelling toe (Instellingen → Weergave of Filters) om spots met `.exe`-bestanden te verbergen,
standaard uit.

## 3. Klein punt: los voorbeeldfragment per muzieknummer

Nu toont de muziekplugin volledige tracks. Start heeft daarnaast een los ~30-seconden-voorbeeld
per nummer (iTunes-preview). Onderzoek of een vergelijkbaar kort voorbeeld haalbaar is zonder een
externe iTunes-afhankelijkheid (bijv. een fragment van de eigen audiobron), en bouw het als dat
redelijk eenvoudig kan; beschrijf anders in het verslag waarom niet.

## Niet in dit werkpakket

- Zoals eerder: de Jellyfin-plugin, WebView2-desktopexe, licentiecontrole/openbaar maken, en de
  "Cast en regie"-layoutbug (wacht op screenshot) horen hier niet bij.
- Echte LXC-/Linux-hosttests en praktijktests met een echte newsserver blijven bij de eigenaar.

## Testen

`npx tsc -b`, `npm run lint` (0 fouten) en `npm run build` moeten groen blijven in `web/`;
`dotnet test` moet groen blijven voor serverwijzigingen. Werk `docs/nog-te-doen.md` bij en noteer
per punt kort wat er is gebouwd of waarom niet in `docs/opdrachten/074-verslag.md`.

Zoals altijd: lokaal committen, niet pushen (Claude pusht).
