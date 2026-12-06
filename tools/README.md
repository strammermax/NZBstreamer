# tools — externe hulpprogramma's

Alle programma's van anderen die NZBstreamer aanroept, staan hier. Ze worden **ongewijzigd** gebruikt en alleen
als los proces gestart (geen code van ons erin). De server zoekt eerst hier, dan in `PATH`.

Volgorde bij zoeken: `<server-map>/tools/<os>/`, `<server-map>/tools/`, `tools/<os>/` in een bovenliggende map
(ontwikkelen), dan `PATH`.

De bestanden zelf staan **niet in git** (ffmpeg is groter dan GitHub toestaat); `.gitignore` sluit ze uit.

## windows/
| Bestand | Waarvoor | Licentie / bron |
|---|---|---|
| `7z.exe`, `7z.dll` | uitpakken (RAR, 7z, ZIP) — 1.12 | 7-Zip, © Igor Pavlov, GNU LGPL + unRAR-beperking — https://www.7-zip.org |
| `UnRAR.exe` | reserve-uitpakker voor RAR | UnRAR, © Alexander Roshal / win.rar GmbH, freeware — https://www.rarlab.com |
| `par2.exe` | herstellen met PAR2 — 1.12 | par2cmdline-turbo, GPL-2.0 — https://github.com/animetosho/par2cmdline-turbo |
| `par2j64.exe` | reserve-PAR2 | MultiPar (par2j), © Yutaka Sawada, freeware — https://github.com/Yutaka-Sawada/MultiPar |
| `ffmpeg.exe`, `ffprobe.exe` | omzetten voor de browser / info — 5.2 | FFmpeg, GPL — https://ffmpeg.org |

## linux/ (LXC, Docker)
Niet meeleveren; installeren via de pakketbeheerder:
```sh
apt install 7zip par2 ffmpeg        # Debian 12+/Ubuntu 24.04+ (oudere: p7zip-full + p7zip-rar)
```
