# Aider-opdracht 005 — Installatiehandleiding (PvA 2.7)

Bewerk: docs/installatie.md
Lees: start.ps1 tools/README.md README.md

Schrijf een NIEUW bestand `docs/installatie.md` in het **Nederlands**, in Markdown. Wijzig GEEN andere bestanden.
Schrijf alleen wat in de gelezen bestanden staat; verzin geen opties, poorten of commando's.

Opbouw (precies deze kopjes):
1. `# NZBstreamer installeren en starten`
2. `## Wat je nodig hebt` — .NET 10 SDK, Node.js (voor de webclient), PowerShell 7 (`pwsh`), een Usenet-account.
3. `## Hulpprogramma's` — welke programma's in `tools/` horen (7-Zip, par2, ffmpeg …) en waarvoor, zoals in tools/README.md.
   Vermeld dat de programma's niet in git staan en dat de server ze zoekt in `tools/<os>/`, dan `tools/`, dan PATH.
   Voor Linux: `sudo apt install 7zip par2 ffmpeg`.
4. `## Starten` — `pwsh start.ps1`, en `-Alleen server` / `-Alleen web`, met de poorten uit start.ps1 (server 8100, web 5173).
5. `## Eerste keer` — open de webclient, ga naar Instellingen → Verbindingen, vul de newsserver in en klik op testen.
   Daarna halen de spots zich vanzelf op (de eerste keer duurt enkele minuten).
6. `## Problemen` — "poort al in gebruik" (start.ps1 slaat die over) en "ffmpeg ontbreekt" (zet ffmpeg in tools/).

Geen wachtwoorden, servernamen of persoonlijke gegevens in het document.
Klaar = bestand bestaat. Commit lokaal met "Docs: installatie (Aider)". Niet pushen.
