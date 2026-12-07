# Opdracht 041 — subfilters inklappen

Bij Films staan tientallen subfilters als één blok boven de posters, waardoor de lijst ver naar beneden begint.

Maak in `web/`:
1. Boven de lijst een knop "Filters" die het blok opent en sluit (`aria-expanded`, `aria-controls`); standaard dicht.
   De keuze open/dicht onthouden in de browser.
2. Ingeklapt blijven de actieve filters zichtbaar (aanklikken = uitzetten), met "Alles wissen"; de knop toont het aantal,
   bijvoorbeeld "Filters (2)".
3. Uitgeklapt gegroepeerd met een kopje per soort: Formaat, Bron, Taal/ondertitels, Genre, Resolutie, Overig. Het kopje
   hoeft dan niet meer in elke knoptekst.
4. Ctrl/Command om te combineren blijft werken; ook op 390px bruikbaar.

Klaar als: Vitest-tests voor open/dicht, teller en wissen, en `pwsh build.ps1 -Snel` groen. Lokaal committen, niet pushen.
