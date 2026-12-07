# API: spots

Alle paden beginnen bij de server, standaard http://localhost:8100. `messageId` en `groep` altijd URL-coderen.
Fouten komen terug als `{ melding }`, tenzij anders vermeld.

## GET /api/spots
Zoeken in de spots.

| Naam | Soort | Uitleg |
|---|---|---|
| q | tekst | zoekwoorden; elk woord telt als voorvoegsel |
| categorie | getal 0–3 | hoofdcategorie |
| sub | tekst | subcategorieën met komma (AND), bijv. `a9,b4`; codes binnen `|` zijn alternatieven (OR), bijv. `a9|a10,b4` |
| poster | tekst | exacte afzender |
| pagina | getal | vanaf 1 (standaard 1) |
| perPagina | getal | 1–200, standaard 50 |
| gegroepeerd | true/false | true = één rij per film of aflevering, met `versies` = aantal versies |
| veld | titel/spotter | waar `q` in zoekt; leeg = overal |
| jaar | tekst | `2010` of `2005-2010` (jaar in de titel, max. 50 jaar); ongeldig telt niet |
| sorteer | datum/titel/grootte/afzender/score | standaard datum; score = gemiddelde waardering, zonder score achteraan |
| oplopend | true/false | standaard: titel en afzender oplopend, de rest aflopend |
| groep | tekst | alle versies van één groep |

Antwoorden:
- 200: `{ totaal, spots[] }`

## GET /api/spots/sync
Status van het ophalen van spots.

Antwoorden:
- 200: `{ bezig, laatste, hoogste, spots, nieuwLaatsteRonde, laatsteRonde, fout }`

## POST /api/spots/sync
Nu spots ophalen (draait op de achtergrond).

Antwoorden:
- 202: gestart, met de status
- 503: geen newsserver ingesteld

## GET /api/spots/{messageId}
De volledige spot, van de newsserver.

Antwoorden:
- 200: de spot
- 404: niet gevonden
- 502: fout van de newsserver
- 503: geen newsserver ingesteld

## GET /api/spots/{messageId}/nfo
De onbewerkte tekst van het Usenet-artikel: headers, lege scheidingsregel en inhoud (waaronder de spot-XML). De eerste aanvraag haalt HEAD en BODY op; daarna wordt het artikel in de spotdatabase gecachet. De tekst wordt als UTF-8 teruggegeven; ongeldige UTF-8 wordt veilig als Latin-1 weergegeven. Maximum: 512 KiB.

Antwoorden:
- 200: `text/plain; charset=utf-8`
- 404: artikel niet meer aanwezig of ongeldige Message-ID
- 413: artikel groter dan 512 KiB
- 502: fout van de newsserver
- 503: geen newsserver ingesteld

## POST /api/spots/{messageId}/nzb
De NZB van de spot ophalen en opslaan; daarna werken afspelen en downloaden meteen.

Antwoorden:
- 200: `{ id, bestanden, video, wachtwoord }`
- 404: spot of NZB niet gevonden
- 422: de NZB bevat een programma (.exe e.d.); de spot wordt verborgen
- 502: NZB onleesbaar of fout van de newsserver
- 503: geen newsserver ingesteld

## GET /api/spots/{messageId}/afbeelding
De afbeelding van de spot (uit de cache).

| Naam | Soort | Uitleg |
|---|---|---|
| breedte | getal | 200 of 400 = verkleind; weglaten = origineel |

Antwoorden:
- 200: de afbeelding
- 404: geen afbeelding
- 502: fout van de newsserver
- 503: geen newsserver ingesteld

## GET /api/spots/{messageId}/reacties
De reacties op de spot, oudste eerst. Reacties van geblokkeerde spotters staan er niet bij.

Antwoorden:
- 200: lijst met reacties

## GET /api/spots/beste
De beste versie in een groep volgens de releasevoorkeur (Instellingen → Release).

| Naam | Soort | Uitleg |
|---|---|---|
| groep | tekst | verplicht; de groep uit een gegroepeerde zoekvraag |

Antwoorden:
- 200: de spot
- 404: geen versie past binnen de voorkeuren

## GET /api/spots/geblokkeerd
De geblokkeerde spotters.

Antwoorden:
- 200: lijst `{ spotterId, poster, reden, sinds }`

## POST /api/spots/geblokkeerd
Een spotter blokkeren. Zijn spots en reacties verdwijnen uit de lijsten.

Body: `{ spotterId, poster, reden }` (alleen `spotterId` is verplicht, hooguit 64 tekens).

Antwoorden:
- 204: geblokkeerd
- 400: spotter-id ontbreekt of is ongeldig

## DELETE /api/spots/geblokkeerd/{spotterId}
Een blokkade opheffen.

Antwoorden:
- 204: opgeheven
- 404: deze spotter was niet geblokkeerd

## Ondertitels (5.6)
- `GET /api/nzb/{id}/ondertitels`: losse `.srt`/`.vtt` in de NZB, als `{ bestand, taal, label }` (taal uit de naam:
  `nl`, `en`, `de`, `fr`, `es`; Nederlands eerst).
- `GET /api/nzb/{id}/ondertitel?bestand=…`: de ondertitel als WebVTT (`text/vtt`), SRT wordt omgezet; Latin-1 en
  UTF-8 worden allebei goed gelezen. Max 5 MB.
- `GET /api/nzb/{id}/moviehash` → `{ hash, grootte }`: OpenSubtitles-hash van de video (leest 128 KB); geef `hash`
  mee aan de ondertitelplugin. 404 = bestand te klein.

## Centrale blacklist
- `GET /api/instellingen/blacklist` → `{ url, aantal, bijgewerkt }`; `PUT` met `{ url }` (leeg = uit; een ander adres
  wist de oude lijst); `POST /api/instellingen/blacklist/bijwerken` haalt nu op (409 geen adres, 502 bron onbruikbaar).
- Het bestand: per regel een spotter-id (`#` of `//` = commentaar), max. 5 MB. Dagelijks vernieuwd; bij een fout blijft
  de oude lijst staan. Er is geen standaardadres: de gebruiker kiest de bron.

## Bewaarde spots (watchlist)
`GET /api/spots/bewaard` → message-ids · `PUT`/`DELETE /api/spots/{messageId}/bewaard` → 204 ·
`GET /api/spots?bewaard=true` → alleen bewaarde spots. Bewaarde spots gaan mee in de volledige export.

## Aantallen
`GET /api/spots/aantallen?uren=24&spotterUren=72` → `{beeld, series, boeken, erotiek, muziek, spellen, applicaties, spotters:[{poster, aantal}]}`
(geblokkeerde en verborgen spots tellen niet mee; `uren` 1 tot 744).

## Cast en "meer zoals dit"

`GET /api/spots/{messageId}/extra` → `{ regie: [{ naam, rol, foto, id }], cast: [{ naam, rol, foto, id }], verwant: [{ messageId, titel, jaar, poster, waardering }] }`

Alleen voor beeld (categorie 0); verwante titels van TMDB staan er alleen in als er ook een eigen spot van is. Zonder TMDB-sleutel of met posters uit: 503; TMDB onbereikbaar: 502.

## Echte inhoud van een archief

`GET /api/nzb/{id}/inhoud` → `{ bestanden: [{ naam, grootte, versleuteld }] }`, gelezen uit het eerste RAR-volume. Wachtwoord nodig: 409 met `wachtwoordNodig`; geen RAR: 409.
