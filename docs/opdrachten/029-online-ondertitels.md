# Opdracht 029: online ondertitels in de speler

**Voor:** Codex (alleen `web/`). **Hangt af van:** 028. **Server:** plugin "ondertitels" (5.6), zie `docs/plugins.md`.

## Wat
In het ondertitelmenu van de speler (028), onder de ondertitels uit de release:
1. Knop **"Online zoeken"**. Roept `GET /api/plugin/ondertitels/zoek` aan met wat bekend is: `titel` en `jaar` (uit
   TMDB-info of de releasenaam), `seizoen`/`aflevering` bij series, `tmdb`/`imdb` als die er zijn, en `release` =
   de releasenaam (voor de beste timing). Vraag eerst `GET /api/nzb/{id}/moviehash` en geef `hash` mee (mislukt dat,
   dan zonder). Types `GevondenOndertitel` en `MovieHash` in `typen.ts`.
2. Toon de resultaten (max 10): taal, naam, downloads; badge **"past precies"** als `hashKlopt`, **"SDH"** als
   `slechthorend`. De eerste (beste) staat bovenaan en is voorgeselecteerd.
3. Kiezen voegt een `<track>` toe met `src="/api/plugin/ondertitels/ondertitel/{encodeURIComponent(id)}"` en zet hem aan.
4. Fouten: 503 → "Ondertitelplugin niet actief of API-sleutel ontbreekt" met link naar het pluginscherm;
   429 → "Daglimiet bereikt"; andere → `detail` uit het antwoord. De speler blijft altijd werken.
5. Is de plugin niet geïnstalleerd (`/api/plugins` bevat geen `ondertitels`), dan geen knop.

## Tests (Vitest)
- zoekvraag bevat de juiste parameters (film en serie), alles gecodeerd;
- badges; eerste voorgeselecteerd; kiezen maakt een track met juiste src;
- 503/429-meldingen; geen knop zonder plugin.

## Klaar als
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.
