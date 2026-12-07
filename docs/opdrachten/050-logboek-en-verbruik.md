# Opdracht 050 — Logboek en verbruik voor de pagina Server status (Codex, na 047)

De beheerder wil op **Server status** zien hoeveel de server heeft **gedownload** (van Usenet) en **geserveerd**
(naar clients) per dag, week en maand, wat er is geserveerd, en het logboek. De server houdt dit niet bij.

## Werkwijze

Alleen `src/`, `tests/` en `docs/`, **niet** `web/` (de schermen maakt Claude). Geen `git add -A`, `stash`, `clean` of
`reset`; lokaal committen, niet pushen. Native AOT: elke DTO en elk teruggegeven type (ook `List<T>`) registreren, en
de server na de wijziging echt starten en de routes aanroepen.

## 1. Verbruik

### Gedownload (Usenet → server)

Alle bytes die van de newsservers binnenkomen, geteld in de NNTP-verbinding zodat niets wordt gemist: streamen,
eigen downloads, spots en afbeeldingen ophalen, controles en snelheidstests. Per dag opgeteld; geen regel per
artikel, en het tellen mag de downloadsnelheid niet merkbaar vertragen. Niet per gebruiker.

### Geserveerd (server → client)

Tel de bytes die **werkelijk naar een client zijn verzonden**, ook bij afgebroken verzoeken en Range-verzoeken:

- `stream` — `/api/stream/{id}` en `/api/stream/{id}/mp4`
- `download` — eigen downloads: los bestand en zip
- `nzb` — het NZB-bestand

Niet tellen: webclient, afbeeldingen, JSON.

Opslag in `data/verbruik.db` (SQLite). De vele Range-verzoeken van één kijkbeurt worden **één regel**: zelfde
gebruiker, zelfde release, zelfde soort, minder dan 30 minuten ertussen. Velden: begin, eind, soort, NZB-id, titel,
gebruikersnaam (leeg zonder accounts), bytes. Tussentijds wegschrijven, zodat een lopende stream al zichtbaar is.
De snelheidstest telt ook mee. Een fout bij het wegschrijven mag de server niet stoppen; bewaar bytes voor een volgende
flush en probeer opnieuw. Regels ouder dan 13 maanden opruimen.

- `GET /api/verbruik/totalen?per=dag|week|maand` — `[{ periode, gedownload, geserveerd, stream, download, nzb }]` (`geserveerd` = de drie soorten samen), nieuwste eerst;
  30 dagen, 12 weken (maandag t/m zondag) of 12 maanden, in de tijdzone van de server, ook lege perioden.
- `GET /api/verbruik?pagina=&perPagina=` — `{ totaal, items: [...] }`, nieuwste eerst.

## 2. Logboek

Een eigen `ILoggerProvider` die de laatste meldingen vanaf `Information` bewaart (ook na een herstart, begrensd in
grootte). Verzoeken per stuk niet loggen. Foutmeldingen bevatten bruikbare details en exception-informatie. Pluginfouten
(stderr, mislukte acties/gebeurtenissen en crash/herstart) komen ook in dit logboek.

- `GET /api/logboek?niveau=&zoek=&aantal=` — `[{ tijd, niveau, bron, tekst }]`, nieuwste eerst.
- `GET /api/logboek/bestand` — hetzelfde als tekstbestand.

Wachtwoorden, API-sleutels, tokens en querystrings met sleutels worden gemaskeerd **voordat** ze worden opgeslagen.

## 3. Usenet-check met titel

`GET /api/beschikbaarheid` geeft per uitslag ook `titel` (leeg als onbekend).

## Rechten

`/api/verbruik*` en `/api/logboek*` alleen voor beheerders als accounts aan staan; niet voor plugin- of
spelerssleutels.

## Klaar wanneer

Tests voor: gedownloade bytes tellen mee (ook de snelheidstest) en blijven bewaard na herstart, Range en afgebroken
verzoek tellen alleen wat verzonden is, samenvoegen tot één regel, grenzen van dag, week en maand, 403 voor een gewone
gebruiker, gemaskeerde foutdetails en plug-infouten, en dat een schrijffout de server niet stopt.
