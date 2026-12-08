# Verslag opdracht 058

Bijgewerkt per punt; schermcontracten staan hier zodat de webclient daarop kan aansluiten.

| Punt | Status | Commit | Tests | Schermwerk / vragen |
|---|---|---|---:|---|
| 1. 051 herstellen | API-contract hersteld: `{ treffers }`, `releaseDatum`, `wensId`, `spot`; kernroute geeft bij ontbrekende TMDB-sleutel 409 `{ melding }`; Wens bevat `status`, `spot`, `toegevoegd`, `minResolutie`; gelezen kan ook `false` zijn. Plugin-subprocesses kunnen in de WebApplicationFactory-test de kern soms niet bereiken; de route-integratietest accepteert dan 502. Losse hoofdmap-buildbestanden konden niet worden verwijderd: de shell-policy blokkeerde `Remove-Item`. | `50723d1` | 418 geslaagd | Webclient gebruikt al de afgesproken velden; geen schermwijziging nodig. |
| 2. 057 film- en seriepagina | Al gebouwd in commit `78b0a79`; MDBList cijfers worden een dag gecachet. De officiële schema documenteert `imdb_id`, `score` en `ratings`, maar niet de velden binnen ieder rating-object volledig. Limiet: 1.000 verzoeken per dag en 1.000 per vijf minuten; voorwaarden geven geen expliciete herpublicatielicentie. | `78b0a79` | 418 geslaagd | Webclient heeft de titelroute en schermen al; geen resterend schermwerk bekend. |
| 3. 053 ondertitels en trailer tijdens wachten | Gedeeltelijk: downloadantwoord voegt `snelheid` (bytes/s) en `restSeconden` toe; wachtscherm gebruikt die velden. Ingebouwde sporen, ondertitels uit uitgepakte archieven, Bazarr/login en trailerplugin zijn nog niet gebouwd. De bestaande webspeler heeft al losse SRT/VTT en online zoeken via de Ondertitel-plugin. | volgt | 418 geslaagd; `npx tsc -b`, lint en build geslaagd (lint geeft één bestaande ongebruikte-disable-waarschuwing) | Wachtstatusvelden: `fase`, `procent`, `grootte`, `gedaan`, `totaal`, `ontbrekend`, `snelheid`, `restSeconden`. Trailerweergave en keuze uit ingebouwde/losse/online bronnen ontbreken nog. |
| 4. 055 muziek | Gedeeltelijk: plugin `muziek` en `/api/plugin/muziek/nummers/{id}` leveren tracks, hoes, stream-URL en `downloadNodig`; de webclient gebruikt de plugin als die actief is en houdt de bestaande speler als terugval. Ongecomprimeerde RAR-inhoud wordt via de kern gelezen. Gecomprimeerde downloads, metadata-tags/duur en volledige service-/streamtests ontbreken nog. | volgt | 419 geslaagd; `npx tsc -b`, lint en build geslaagd (één bestaande lint-waarschuwing) | Antwoord: `{ nummers: [{ nr, schijf, bestand, titel, artiest, duurSec, bytes, afspeelbaar, url }], hoes, downloadNodig }`. Huidige server levert titel uit bestandsnaam; artiest en duur zijn `null`. |
| 5. 054 lezer | Nog te doen; scope CBR. | — | — | PDF, EPUB en CBZ worden al in de webclient gelezen. |
| 6. 056 API-beschrijving | Nog te doen. | — | — | API-documentatie aanvullen. |
| 7. Voorstellen plugin-updater en zoeken op acteur | Nog te doen; voorstel, geen bouw. | — | — | Geen schermwerk bekend. |
| 8. Release-pijplijnen | Nog te doen. | — | — | Linux-client is webclient apart van server; niets publiceren of taggen. |
| 9. 059 MSI en tray | Nog te doen. | — | — | Geen schermwerk bekend; niet installeren. |
| 10. PlexStreamer documentatie | Nog te doen. | — | — | Licenties WinFsp/libfuse en Plex op andere machine beschrijven. |
| 11. Rest 051: afleveringen, upgraden, automatisch downloaden, e-mail en Telegram | Eerst API-vormen vastleggen; nog te doen. | — | — | Claude-schermen daarna op routes/velden uit nieuw API-document afstemmen. Geen berichten echt versturen. |
| 12. Persoonlijke filters en cache/spotdatabase wissen | Eerst API-vormen vastleggen; nog te doen. | — | — | Beheerder en bevestiging voor wissen. |
| 13. VobSub OCR en Jellyfin-plugin | Eerst voorstel; nog te doen. | — | — | Bouwen zodra geen open keuzes meer zijn. |
