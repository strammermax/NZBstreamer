# Verslag opdracht 058

Bijgewerkt per punt; schermcontracten staan hier zodat de webclient daarop kan aansluiten.

| Punt | Status | Commit | Tests | Schermwerk / vragen |
|---|---|---|---:|---|
| 1. 051 herstellen | API-contract hersteld: `{ treffers }`, `releaseDatum`, `wensId`, `spot`; missende TMDB-sleutel geeft 409 `{ melding }`; Wens bevat `status`, `spot`, `toegevoegd`, `minResolutie`; gelezen kan ook `false` zijn. Losse hoofdmap-buildbestanden konden niet worden verwijderd: de shell-policy blokkeerde `Remove-Item`. | volgt | 418 geslaagd | Webclient gebruikt al de afgesproken velden; geen schermwijziging nodig. |
| 2. 057 film- en seriepagina | Al gebouwd in commit `78b0a79`; MDBList cijfers worden een dag gecachet. De officiële schema documenteert `imdb_id`, `score` en `ratings`, maar niet de velden binnen ieder rating-object volledig. Limiet: 1.000 verzoeken per dag en 1.000 per vijf minuten; voorwaarden geven geen expliciete herpublicatielicentie. | `78b0a79` | 418 geslaagd | Webclient heeft de titelroute en schermen al; geen resterend schermwerk bekend. |
| 3. 053 ondertitels en trailer tijdens wachten | Nog te doen. | — | — | Te bepalen na inspectie van het bestaande scherm en API. |
| 4. 055 muziek | Nog te doen. | — | — | Eerst inventariseren wat de webclient al doet. |
| 5. 054 lezer | Nog te doen; scope CBR. | — | — | PDF, EPUB en CBZ worden al in de webclient gelezen. |
| 6. 056 API-beschrijving | Nog te doen. | — | — | API-documentatie aanvullen. |
| 7. Voorstellen plugin-updater en zoeken op acteur | Nog te doen; voorstel, geen bouw. | — | — | Geen schermwerk bekend. |
| 8. Release-pijplijnen | Nog te doen. | — | — | Linux-client is webclient apart van server; niets publiceren of taggen. |
| 9. 059 MSI en tray | Nog te doen. | — | — | Geen schermwerk bekend; niet installeren. |
| 10. PlexStreamer documentatie | Nog te doen. | — | — | Licenties WinFsp/libfuse en Plex op andere machine beschrijven. |
| 11. Rest 051: afleveringen, upgraden, automatisch downloaden, e-mail en Telegram | Eerst API-vormen vastleggen; nog te doen. | — | — | Claude-schermen daarna op routes/velden uit nieuw API-document afstemmen. Geen berichten echt versturen. |
| 12. Persoonlijke filters en cache/spotdatabase wissen | Eerst API-vormen vastleggen; nog te doen. | — | — | Beheerder en bevestiging voor wissen. |
| 13. VobSub OCR en Jellyfin-plugin | Eerst voorstel; nog te doen. | — | — | Bouwen zodra geen open keuzes meer zijn. |
