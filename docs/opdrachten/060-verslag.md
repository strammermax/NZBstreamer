# Verslag opdracht 060 — vervolg

- `test.json` is nu ook uitgesloten van Docker build-contexten; `.gitignore` sloot het al uit. De bestaande consolewizard en webwizard-controles blijven ongewijzigd.
- `test.json` importeert nu bij eerste start instellingen, geheimen, gebruikersmodus/beheerder, downloadmap, SABnzbd en plugin-ZIP's met instellingen. `--inrichting <bestand>`, `NZBSTREAMER_INRICHTING` en het bestand naast de exe worden ondersteund; ongeldige invoer toont alleen veldnamen en laat de wizard beschikbaar. `test.voorbeeld.json` bevat fictieve invulwaarden.
- `test.json` staat in `.gitignore` en `.dockerignore`; bewaar het zelf veilig, want het kan wachtwoorden en API-sleutels bevatten. Het wordt niet verwijderd en staat niet in de pakketten.
- Deze opdracht is nog niet klaar: importeren van versleutelde exportbestanden in de eerste stap, de plugin-doelenkeuze en ondertekende online plugin-catalogus ontbreken. De huidige wizard vraagt nog om losse plugin-ZIP-paden.
- Bestaande dekking omvat nieuwe tegenover bestaande installatie, installatiecode, herstart zonder verlies, console-invoer, geheime velden, SABnzbd en metadata. De concrete route voor het hervatten van een mislukte webinrichting heeft geen gerichte regressietest.
- Keuze nodig voor een openbare catalogus: welke vertrouwde sleutel/rotatieprocedure en catalogusbron worden gebruikt? Vastgelegd in `docs/nog-te-doen.md`; lokale plugins blijven bruikbaar.
- Gecontroleerd: gerichte `InstallatieWizardTests`; geen echte externe diensten aangeroepen.

## Wizardimport in eerste stap (opdracht 072 punt 14)

De eerste stap ondersteunt nu versleutelde NZBstreamer-exporten en `test.json`. Voor beide toont de preview welke categorieën terugkomen zonder geheimen te tonen. De gebruiker kiest welke plugininstellingen meekomen; ontbrekende plugininstellingen worden overgeslagen en plugin-ZIP's uit test.json kunnen bij de import worden geüpload. Exportstructuur en pluginconfiguraties worden gevalideerd vóór opslag.

`plugins.ps1` maakt per build `plugins-catalogus.json` met versie, bestand, grootte en SHA-256, en velden `sleutelId`/`handtekening` die bewust leeg blijven. De releaseworkflow publiceert dit manifest. De wizard zoekt alleen de release `pc-v<serverversie>` en toont de bijbehorende downloads. De GitHub-repository was op 9 december niet toegankelijk (404), dus de online releasecatalogus kon niet met echte openbare assets worden getest. ZIP's worden alleen als download aangeboden; zonder eigenaarsleutel vindt geen automatische ondertekeningcontrole of plugininstallatie plaats.

Controle: 492 servertests geslaagd; `npx tsc -b`, `npm run lint` (0 fouten) en `npm run build` geslaagd.
