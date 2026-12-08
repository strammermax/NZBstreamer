# Rest-API opdracht 051: voorstel contract

Deze routes vullen de bestaande wensenlijstplugin aan. JSON gebruikt camelCase. Meldingen blijven ook in de lokale
lijst bestaan wanneer externe afleverkanalen uitstaan of niet bereikbaar zijn.

## Volgen en afleveringen

- `GET /api/plugin/wensenlijst/volgen/{wensId}` → `{ wensId, aan, afleveringen: [{ seizoen, aflevering, titel, status, spot, meldingId }] }`.
- `PUT /api/plugin/wensenlijst/volgen/{wensId}` body `{ aan }` → bijgewerkte vorm; afleveringen worden door de plugin herkend uit nieuwe spotreleases.
- Volgen is per gebruiker en serie. Een nieuwe episode wordt alleen één keer als melding toegevoegd.

## Versie upgraden

- `POST /api/plugin/wensenlijst/wensen/{wensId}/upgrade` body `{ minimumResolutie }` → `202 { taakId, fase }`; `409 { melding }` als er geen hogere, passende release bestaat.
- `GET /api/plugin/wensenlijst/upgrades/{taakId}` → `{ taakId, fase, procent, vorigeSpot, nieuweSpot, melding }`.
- De taak blijft na een serverherstart gevolgd worden. Vergelijk resolutie met de huidige gevonden spot; vervang de voorkeursspot pas na volledig geslaagde download. Een mislukking behoudt de oude versie.

## Automatisch downloaden

- `GET /api/plugin/wensenlijst/automatisch` → `{ aan, minimumResolutie }`; standaard `{ aan:false, minimumResolutie:null }`.
- `PUT /api/plugin/wensenlijst/automatisch` body `{ aan, minimumResolutie }`.
- Uitgeschakeld betekent dat een treffer alleen een melding oplevert. Aan betekent de eigen NZB in de bestaande downloadwachtrij zetten; de instelling is per gebruiker en limieten voorkomen dubbele taken. `minimumResolutie` is optioneel en wordt vergeleken met de releasehoogte.

## E-mail en Telegram

Beheerders beheren kanaalinstellingen onder `/api/instellingen/wensen-meldingen`.

- `GET /api/instellingen/wensen-meldingen` → `{ email: { aan, host, poort, gebruiker, afzender, geadresseerde, tls, sleutelIngesteld }, telegram: { aan, botTokenIngesteld, chatIdIngesteld } }`.
- `PUT` accepteert `{ email: { aan, host, poort, gebruiker, afzender, geadresseerde, tls }, telegram: { aan }, smtpWachtwoord, telegramBotToken, telegramChatId, wisSmtpWachtwoord, wisTelegramGegevens }`. Geheimen worden in `secrets.json` bewaard, nooit teruggestuurd of gelogd; lege geheime velden behouden de huidige waarde.
- `POST /api/instellingen/wensen-meldingen/test` body `{ kanaal:"email"|"telegram" }` verstuurt een expliciete testmelding. In tests wordt de transportlaag vervangen door een fake; er gaat nooit een echt bericht uit.
- Alle kanalen staan standaard uit. Een mislukte externe verzending wordt gemaskeerd in het logboek en verandert de interne wensenmelding niet.

## Beveiliging en foutvorm

Instellingenroutes zijn uitsluitend voor beheerders. Pluginroutes zijn gebruikersroutes en werken met de bestaande
gebruikerscontext; een plugin- of streamingsleutel krijgt geen toegang. Validatiefouten zijn `400 { melding }`,
ontbrekende wens/taak `404 { melding }`, conflictsituaties `409 { melding }`. Alle request/response-DTO's worden in
de Native AOT-context geregistreerd.
