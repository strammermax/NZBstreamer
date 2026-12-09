# Bijdragen aan NZBstreamer

## Bouwen en controleren

Vereisten: .NET 10 SDK, Node.js/npm en PowerShell 7.

- Volledige lokale controles: `pwsh ./build.ps1`
- Alleen .NET-tests: `dotnet test -c Release`
- Webclient: vanuit `web/` `npm ci`, `npx tsc -b`, `npm run lint`, `npm test` en `npm run build`
- Lokale release bouwen: `pwsh ./release.ps1` (maakt alleen lokale bestanden onder `dist/release/`)

Voeg bij nieuw gedrag passende tests toe. Houd de webclient groen op TypeScript, lint en build.

## Wijzigingen indienen

Werk op een eigen branch. Gebruik korte commits met een werkwoord, bijvoorbeeld `Voeg test toe voor importvalidatie`. Houd wijzigingen klein en beschrijf gedrag en controles in de pull request. Voeg geen wachtwoorden, API-sleutels, `test.json`, releasebestanden of privégegevens toe.

## Licenties en privébestanden

De oorspronkelijke servercode is onder AGPL-3.0 gelicentieerd (zie `LICENSE`). De meegeleverde webclient bevat commerciële SmartAdmin-templatebestanden en valt niet automatisch onder die licentie. SmartAdmin en commerciële assets zijn geen open-source bijdragebestanden; kopieer, publiceer of herdistribueer ze niet zonder toestemming/licentiecontrole. Derdepartijcomponenten houden hun eigen voorwaarden; raadpleeg `THIRD-PARTY-NOTICES.md`.
