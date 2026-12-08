# Verslag opdracht 060 — vervolg

- `test.json` is nu ook uitgesloten van Docker build-contexten; `.gitignore` sloot het al uit. De bestaande consolewizard en webwizard-controles blijven ongewijzigd.
- Deze opdracht is nog niet klaar: automatische inrichting vanuit `test.json`, importeren van versleutelde exportbestanden in de eerste stap, de plugin-doelenkeuze en ondertekende online plugin-catalogus ontbreken. De huidige wizard vraagt nog om losse plugin-ZIP-paden.
- Bestaande dekking omvat nieuwe tegenover bestaande installatie, installatiecode, herstart zonder verlies, console-invoer, geheime velden, SABnzbd en metadata. De concrete route voor het hervatten van een mislukte webinrichting heeft geen gerichte regressietest.
- Keuze nodig voor een openbare catalogus: welke vertrouwde sleutel/rotatieprocedure en catalogusbron worden gebruikt? Vastgelegd in `docs/nog-te-doen.md`; lokale plugins blijven bruikbaar.
