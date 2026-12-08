# Opdracht 062 — Goed testen (Codex, voorrang boven nieuwe functies)

Besluit eigenaar: het belangrijkste is dat de code goed getest wordt.

1. **Meten**: dekking van de servertests per onderdeel; noem in `062-verslag.md` wat nauwelijks of niet getest is.
2. **Webtests terugbrengen** (Vitest + Testing Library, `npm test` in `web/`): zoeken en filteren, spotdetail, speler
   (afspelen, doorspoelen, ingepakte release), downloads, boeken, muziek, wensenlijst, meldingen, instellingen met
   geheimen, aanmelden en rechten.
3. **Hele keten**: tests met de nagebootste newsserver van NZB tot en met stream met Range, voor los bestand, RAR4, RAR5,
   met wachtwoord, meerdere delen, ontbrekende artikelen en verbroken verbinding.
4. **Echte server en plugins**: elke plugin als los proces starten en zijn routes aanroepen. De test die nu 502
   accepteert (058-verslag punt 1) moet het echte antwoord eisen; zoek de oorzaak.
5. **Browser**: een kleine rooktest tegen de gebouwde server (starten, zoeken, detail openen).
6. **Het pakket**: `release.ps1` en `release.yml` starten de uitgepakte zip en controleren `/api/health` en de webpagina.

## Codecontrole: .NET-analyzers en ESLint (keuze eigenaar, geen externe dienst)

7. **.NET**: ingebouwde analyzers aan voor alle projecten (`Directory.Build.props`: `AnalysisLevel` latest, aanbevolen
   regels, `EnforceCodeStyleInBuild`); bekijk eerst de meldingen, los echte fouten op, daarna worden waarschuwingen in
   `pushcheck.ps1` en CI fouten.
8. **Web**: strengere ESLint met typebewuste regels (typescript-eslint) en React-hooks; `npm run lint` zonder fouten en
   zonder waarschuwingen. Overgenomen SmartAdmin-demomappen die niet gebruikt worden mogen uitgesloten of verwijderd
   worden; meld welke.
9. Een regel uitzetten of onderdrukken alleen met een korte reden erbij. Meld aantallen vóór en na in het verslag.

Regels: een test die faalt niet afzwakken of overslaan om groen te krijgen; vind je een fout in de code, herstel die en
noem hem in het verslag. Geen echte accounts, niets versturen. Alles draait mee in `pushcheck.ps1`. Commit per punt.
