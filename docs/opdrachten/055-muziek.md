# Opdracht 055 — Plugin "Muziek" (Codex, na 054)

Muziek luisteren in de browser. Een album bestaat meestal uit **meerdere audiobestanden**: die vormen samen één
afspeellijst. Het gedrag van de muziekspeler van Start is alleen inspiratie; **geen code van Start overnemen**.

## Werkwijze

Alleen `src/`, `tests/`, `docs/` en `plugins.ps1`, **niet** `web/` (speler en schermen maakt Claude). Geen
`git add -A`, `stash`, `clean` of `reset`; lokaal committen, niet pushen. Native AOT: alles registreren, server en
plugin echt starten.

## Plugin `src/Plugins/Muziek` (id `muziek`)

De webclient heeft al een tabblad **Muziek** op de detailpagina: losse bestanden en ongecomprimeerde RAR, per nummer
spelen en downloaden via `/api/stream/{id}?bestand=`. Voeg toe wat daar ontbreekt. Geen iTunes of andere voorbeelden.

Ontbreekt er iets in de kern-API, voeg dat daar toe.

- Nummerlijst van alle audiobestanden in de release (mp3, flac, m4a, aac, ogg, wav; andere formaten tonen als niet
  afspeelbaar), ook binnen mappen (`CD1`, `CD2`) en in ongecomprimeerde RAR:
  `{ nummers: [{ nr, schijf, bestand, titel, artiest, duurSec, bytes, afspeelbaar }], hoes }`.
  Natuurlijke volgorde (2 vóór 10); titel uit tags als dat goedkoop kan, anders uit de bestandsnaam.
- Elk nummer apart streamen met het juiste `Content-Type` en Range, direct vanaf Usenet.
- Gecomprimeerd of 7z: eerst de eigen download (`?alles=true`), daarna dezelfde lijst en dezelfde stream.
- Hoes: `folder.jpg`/`cover.jpg` uit de release, anders de spotafbeelding.
- Streamen met een beperkte sleutel, zodat het hele album als `.m3u` in een externe speler kan.
- Streams tellen mee in het verbruik (050).

## Later (niet nu)

Afspeellijsten, favorieten, albumgegevens van MusicBrainz.

## Klaar wanneer

Tests voor: album met meerdere bestanden en twee schijven, volgorde, ongecomprimeerde RAR, gecomprimeerd (eerst
downloaden), niet-afspeelbaar formaat, beperkte sleutel (alleen die release).
