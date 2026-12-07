# Opdracht 046 — Pluginplatform: wat koppelingen van de kern nodig hebben (Codex)

SABnzbd, de streamingbibliotheek (Jellyfin) en later Kodi en Plex worden **plugins**. Nu kan dat nog niet:

- de kern-API voor plugins is alleen `GET /api/kern/instellingen` (en de SDK kan ook alleen dat);
- `Gebeurtenissen` staat in het manifest, maar de kern doet er niets mee;
- een plugin kan geen knop bij een spot aanbieden;
- `/api/plugin/<id>/…` is alleen voor beheerders, terwijl een gewone gebruiker nu SABnzbd en de bibliotheek mag gebruiken.

Deze opdracht maakt alleen het platform. **SABnzbd en de bibliotheek blijven in de kern** tot de vervolgopdrachten.

## Werkwijze

- Alleen `src/`, `tests/` en `docs/`. **Niet aankomen: `web/` en `web-old/`.** Daar kan niet-gecommit werk staan.
- Geen `git add -A`, `git stash`, `git clean`, `git checkout .` of `git reset`. Voeg alleen je eigen bestanden toe.
- Testen met `dotnet test -c Release`.
- Lokaal committen, niet pushen of pullen; Claude pusht na controle.
- Native AOT: elke DTO in `ServerJson` / `PluginJson` / `SdkJson`, geen reflectie.

## 1. Kern-API voor plugins

Alles onder `/api/kern/`, alleen met een geldig `X-Plugin-Token` (anders 401), ook als accounts aan staan.

| Route | Antwoord |
|---|---|
| `GET /api/kern/spots?categorie=&groep=&sinds=&pagina=&perPagina=` | zelfde vorm als `/api/spots`, gegroepeerd mogelijk, nieuwste eerst |
| `GET /api/kern/spots/beste?groep=` | beste versie volgens de releasevoorkeur |
| `GET /api/kern/spots/{messageId}` | titel, categorie, subcategorieën, grootte, datum, groep, TMDB-titel en -jaar als bekend |
| `POST /api/kern/spots/{messageId}/nzb` | haalt de NZB, antwoord `{ id, naam }` |
| `GET /api/kern/nzb/{id}/bestand` | de NZB zelf (voor SABnzbd) |
| `POST /api/kern/nzb/{id}/streamadres` | `{ url }` met een sleutel die alleen voor die stream geldt (bestaande `bibliotheek:<id>`-scope) |

Een plugin krijgt **nooit** het newsserverwachtwoord, andermans pluginsleutels of gebruikersgegevens.

## 2. Gebeurtenissen

Staat `spots-nieuw` in `gebeurtenissen`, dan doet de kern na elke ophaalronde met nieuwe spots
`POST http://127.0.0.1:<poort>/gebeurtenis` met `{ "soort": "spots-nieuw", "aantal": 12 }`.
Niet wachten op de plugin; een fout of time-out (5 s) alleen loggen. Onbekende namen in het manifest negeren.

## 3. Acties bij een spot

Nieuw optioneel veld in `plugin.json`:

```json
"acties": [
  { "id": "stuur", "label": "SABnzbd", "icoon": "zap", "bij": "nzb", "categorieen": [0, 1, 2, 3], "rol": "gebruiker" }
]
```

- `bij`: `spot` of `nzb`. `rol`: `gebruiker` of `beheerder` (standaard `beheerder`). `categorieen` mag weg (= alle).
- `GET /api/plugins/acties`: de acties van **draaiende** plugins die deze gebruiker mag uitvoeren. Voor iedereen.
- `POST /api/plugins/acties/{plugin}/{actie}` met `{ messageId }` of `{ nzbId }`: de kern controleert de rol en stuurt
  door naar `POST /actie/{actie}` van de plugin. Antwoord van de plugin: `{ "melding": "…" }`, bij een fout 4xx/5xx
  met dezelfde vorm.
- `/api/plugin/<id>/…` blijft alleen voor beheerders.
- Ongeldige acties (dubbel id, onbekende `bij` of `rol`) maken het manifest ongeldig, zoals bij instellingen.

## 4. SDK, voorbeeld en documentatie

- `NZBstreamer.PluginSdk`: methodes voor de nieuwe kern-routes, en `MapGebeurtenis` / `MapActie`.
- `src/Plugins/Voorbeeld` en `templates/plugin`: één voorbeeldactie en één gebeurtenis.
- `docs/plugins.md` bijwerken.
- Contract voor de webclient in `web/src/api/typen.ts` **niet** zelf wijzigen: beschrijf de vormen in `docs/plugins.md`.

## Klaar wanneer

Tests voor: elke kern-route met en zonder token (ook met accounts aan), een gewone gebruiker mag een
`gebruiker`-actie en krijgt 403 op een `beheerder`-actie, een trage of kapotte plugin houdt de ophaalronde niet op,
en het streamadres werkt alleen voor die ene NZB.

## Daarna (aparte opdrachten, nu niet doen)

| Nr | Werk |
|---|---|
| 047 | Plugin `sabnzbd`: adres en sleutel als plugininstellingen, actie "SABnzbd", wachtrij; bestaande instellingen overnemen; daarna uit de kern |
| 048 | Plugin `bibliotheek` (Jellyfin, Kodi, Emby via `.strm`): map, serveradres, automatisch toevoegen; bestaande bibliotheek en `bibliotheek.db` overnemen; daarna uit de kern |
| later | Plugin `plex` (virtuele map), plugin voor in Jellyfin zelf, Kodi-plugin |

De schermen (knoppen uit `/api/plugins/acties`, tabbladen weg uit Instellingen) maakt Claude.
