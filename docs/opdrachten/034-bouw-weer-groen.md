# Opdracht 034: bouw weer groen (EERST doen, vóór 032 en fase 9)

**Voor:** Codex. Na fase 8 falen 6 van de 125 webtests (335 servertests groen). Claude pusht niet zolang dit rood is.

1. `Speler.test.tsx` (VLC-adres): `api.streamUrl` zet een los `?` achter het adres zonder wachtwoord/bestand
   (`/api/stream/film%2Fid?`). Dat is een fout in de code: geen `?` zonder parameters.
2. `Speler.test.tsx` (wachtwoord): spatie wordt nu `+` in plaats van `%20`. Houd `%20` (`encodeURIComponent`), want het
   adres gaat ook naar externe spelers.
3. `Instellingen.test.tsx`: de opslag stuurt nu ook `bijnaam`. Bedoeld (8.7): test aanpassen.
4. `Plugins.test.tsx` (2×): statustekst "Draait · herstart 2 keer" / "Gestopt: …" wordt niet meer gevonden na de
   aan/uit-knop (8.13). Uitzoeken of het scherm of de test fout is.
5. `Posters.test.tsx` "verbergt uitgezette hoofdcategorieën": waarschijnlijk toont de nieuwe filterbalk (8.2) een
   uitgezette categorie. Controleren; is dat zo, dan het scherm herstellen, niet de test.

Voortaan: vóór elke commit `pwsh build.ps1 -Snel` (met tests), ook als alleen types of build geslaagd zijn.

## Klaar als
`pwsh build.ps1 -Snel` helemaal groen; lokaal committen, niet pushen.
