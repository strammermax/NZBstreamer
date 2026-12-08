# 066 - Echte titel, artiest, album en duur bij muziek

## Besluit eigenaar (8 december)
Bibliotheek: **TagLib-Sharp**.

## Wat er nu gebeurt
`src/Plugins/Muziek/Program.cs`: `Nummer.Titel` komt uit de bestandsnaam (`MuziekLijst.Titel`), `Artiest` en
`DuurSec` zijn altijd `null`. De bestanden worden gestreamd, niet eerst los op schijf gezet.

## Opzet
- NuGet-pakket TagLib-Sharp (of de actief onderhouden fork `TagLibSharp` op NuGet; controleer welke het is).
- Bij het opbouwen van `Nummer`: lees tags via een `Stream` (niet het hele bestand downloaden als dat te
  vermijden is — kijk of TagLib-Sharp met een beperkte read-only stream/range kan werken, anders eerst de
  benodigde bytes ophalen zoals de rest van de plugin al met `kern` doet).
- Val terug op de huidige bestandsnaam-titel als er geen tag is, een tag niet leesbaar is, of het lezen te lang
  duurt. Nooit de hele aanvraag laten mislukken door een kapotte tag.
- Albumnaam en jaar meenemen in `Nummer` als dat zonder grote herstructurering kan; anders in een losse opdracht.
- Duur in hele seconden (`DuurSec`), zoals het bestaande veld al verwacht.

## Testen
- Unit tests met een paar kleine audiobestanden met bekende tags (in testdata, klein formaat, geen auteursrechtelijk
  beschermde muziek: zelf gegenereerde toon of stilte met tags volstaat).
- Test de terugval: bestand zonder tags, beschadigd bestand, onbekend formaat.
- `npm run build`/`npm test` in web/ raken dit niet; alleen servertests.
