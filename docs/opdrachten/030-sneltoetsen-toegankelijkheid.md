# Opdracht 030: sneltoetsen en toegankelijkheid

**Voor:** Codex (alleen `web/`). **Server:** niets nodig.

## Wat
1. **Speler-sneltoetsen** (alleen als de focus niet in een invoerveld staat): spatie/k = pauze, ←/→ = 10 s terug/vooruit,
   j/l = 30 s, ↑/↓ = volume, m = dempen, f = volledig scherm, c = ondertitels aan/uit (laatst gekozen of de eerste).
2. **Lijst/posters:** `/` = focus op zoeken, Esc = zoekveld leeg/sluiten, pijltjes + Enter = door kaarten bladeren en
   openen.
3. **Hulp:** `?` opent een venster met alle sneltoetsen (ook via een knop in de kop).
4. **Toegankelijkheid:** alle knoppen met alleen een icoon krijgen een `aria-label`; zichtbare focusrand; dialogen
   houden de focus vast en geven hem terug bij sluiten; kleurcontrast van tekst minstens 4.5:1 in de thema's.

## Tests (Vitest)
- sneltoetsen doen het juiste, en niets als de focus in een invoerveld staat;
- `?` opent en Esc sluit het hulpvenster, focus komt terug;
- icoonknoppen hebben een toegankelijke naam (testing-library `getByRole('button', { name })`).

## Klaar als
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.
