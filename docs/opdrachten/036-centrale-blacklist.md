# Opdracht 036: centrale blacklist in de instellingen

**Status: afgerond 2026-12-07** — Instellingen-tests: 32 geslaagd; volledige snelle build groen (355 NUnit-tests, 134 webtests, productiebuild). Drie bestaande lintwaarschuwingen.

**Voor:** Codex (`web/`). **Server:** klaar, zie `docs/api-spots.md`; type `Blacklist` in `typen.ts`.

Bij Instellingen, bij de geblokkeerde afzenders: veld **adres van de centrale blacklist** (leeg = uit), knop opslaan,
knop **nu bijwerken** (met bezig-status), en eronder "N afzenders, bijgewerkt op …". Toon de `melding` bij een fout en
de veldfout bij een ongeldig adres. Geen adres vooraf invullen.

Tests: opslaan en bijwerken sturen de juiste aanvragen; fouten en lege toestand zijn zichtbaar.
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.

**Resultaat (Codex):** Instellingen → Geblokkeerd bevat nu de centrale blacklist, zonder vooraf ingevuld adres,
met opslaan, handmatig bijwerken, laad-/bezigstatus, foutmeldingen en aantal/bijwerktijd. API-validatiefouten
per adres worden getoond. Tests: 32 Instellingen-tests groen; snelle projectbuild volgt.
