# Opdracht 037: alle instellingen exporteren en importeren

**Voor:** Codex (`web/`). **Server:** klaar (zie `docs/installatie.md` en de opmerking onderaan `typen.ts`).

Een tab of blok **Instellingen → Meenemen**: exporteren (wachtwoord tweemaal, min. 8, antwoord als bestand downloaden)
en importeren (bestand + wachtwoord, base64, met bevestiging "dit overschrijft de instellingen"). Na importeren alle
instellingen opnieuw ophalen. Toon de `melding` bij een fout. Wachtwoord nergens bewaren. Hergebruik de onderdelen van
de plugin-export (027) waar dat kan.

Tests: juiste aanvragen, bevestiging nodig, foutmelding zichtbaar, niets in localStorage.
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.

**Resultaat (Codex):** Tabblad Instellingen → Meenemen exporteert een versleuteld instellingenbestand na
wachtwoordbevestiging, importeert na expliciete overschrijfbevestiging en ververst de instellingenqueries.
Wachtwoorden blijven alleen in formulierstate; serverfouten zijn zichtbaar. Instellingentests: 35 geslaagd.
