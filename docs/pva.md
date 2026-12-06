# Plan van aanpak — NZBstreamer

Doel: NZB's live streamen via een headless server met losse clients (web, desktop, Jellyfin, Kodi, Plex).
GitHub gaat openbaar zodra er een werkende versie is. Geen code van Start (Loek) overnemen; alleen als inspiratie.

Wie: **C** = Claude (ontwerp, kern, review) · **X** = Codex (opdrachten in `docs/opdrachten/`) ·
**A** = Aider/Ollama (kleine klussen: extra tests, documentatie) · **E** = eigenaar (keuzes, testen, publiceren)

## Klaar
- [x] Opzet: .NET 10 Native AOT, NUnit, CI (Linux x64/arm64, Windows, Docker), lokale `build.ps1`
- [x] yEnc-decoder met CRC32, NNTP-verbinding + pool (SSL, inloggen, herstel), nep-newsserver voor tests
- [x] Pluginmanifest (`plugin.json`) en `/api/plugins`, `/api/health`
- [x] Docker-image en LXC-installatie (systemd)
- [x] Webclient (React): posters → detail → speler met nepdata; detailpagina zoals Start (sober)
- [x] Eisen instellingen: `docs/instellingen.md`

## Fase 1 — Werkende stream (eerste openbare versie)
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 1.1 | NZB-parser (XML → bestanden/segmenten) | X | — (branch `codex/nzb-parser`) |
| 1.2 | Review en samenvoegen NZB-parser | C | 1.1 |
| 1.3 | Instellingen-opslag: `settings.json` + `secrets.json` (rechten 600) | C | — |
| 1.4 | Verbindingen: `GET/PUT /api/instellingen/verbindingen` + testknop-endpoint; aparte sync- en streampool | C | 1.3 |
| 1.5 | NzbStream: lezen met Range (seek) over segmenten, vooruit-lezen, cache | C | 1.2 |
| 1.6 | RAR-opslag (store, meerdelig) als stream uitpakken | C/X | 1.5 |
| 1.7 | `/api/stream/{id}` met HTTP Range | C | 1.5 |
| 1.8 | Extra tests (randgevallen parser, Range, pool) | A | 1.2, 1.7 |
| 1.9 | Webclient: Instellingen-scherm (Verbindingen) + speler op echte stream | X | 1.4, 1.7 |
| 1.10 | Testen met echte newsserver en NZB | E | 1.7 |

## Fase 2 — Spots zoeken
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 2.1 | Spotnet-sync (headers/XOVER, spot-XML) | C | 1.4 |
| 2.2 | SQLite + FTS5 zoeken (snel, weinig geheugen) | C | 2.1 |
| 2.3 | API: lijst, zoeken, filters, detail, reacties | C | 2.2 |
| 2.4 | Webclient: nepdata vervangen door echte API | X | 2.3 |
| 2.5 | Posters/IMDb-gegevens ophalen (eigen API-sleutel gebruiker) | X | 2.3 |
| 2.6 | Blacklist + geblokkeerde afzenders, .exe verbergen | X | 2.3 |
| 2.7 | Documentatie API en installatie | A | 2.3 |

## Fase 3 — Clients en plugins
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 3.1 | Plugin-SDK + `dotnet new`-sjabloon, instellingen via schema | C | 1.3 |
| 3.2 | Jellyfin-plugin (praat met de server-API) | C/X | 2.3 |
| 3.3 | Kodi-plugin | X | 2.3 |
| 3.4 | Plex (serverkant) | C | 2.3 |
| 3.5 | Desktop-client (optioneel ingebouwde server) | X | 2.4 |
| 3.6 | SABnzbd-koppeling en downloaden | A/X | 2.3 |
| 3.7 | Weergave-instellingen (categorieën, subfilters) | X | 2.4 |

## Fase 4 — Openbaar
| # | Taak | Wie |
|---|---|---|
| 4.1 | Licentie kiezen, README, bijdragegids | E/C |
| 4.2 | Controle: geen code/teksten van Start, geen geheimen in geschiedenis | C |
| 4.3 | Release-pipeline (AOT-binaries + Docker-image) | C |
| 4.4 | Repo openbaar zetten | E |

## Bewust niet
- Slaapstand op de server
- Bovenbalk-indeling/"Studio", bewegende effecten (sober houden)
