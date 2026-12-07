# Aanmelden en gebruikers

## Server-API

- `GET /api/aanmelden/status` geeft `accountsAan`, `aangemeld`, `naam` en `rol` terug.
- `POST /api/gebruikers/eerste` accepteert `{ "naam", "wachtwoord", "instelcode?", "weergave?" }`. De eerste gebruiker krijgt altijd de rol `beheerder`; lokaal aanmelden vereist geen code. De code staat eenmalig in `data/gebruikers-instelcode.txt` en wordt na accountcreatie verwijderd.
- `POST /api/aanmelden` accepteert `{ "naam", "wachtwoord" }` en zet de sessiecookie `nzbstreamer-sessie`. `DELETE /api/aanmelden` meldt af.
- `GET|POST /api/gebruikers` en `PUT|DELETE /api/gebruikers/{id}` zijn beheerderroutes. `PUT /api/ik/wachtwoord` accepteert `{ "oud", "nieuw" }`; `GET|PUT /api/ik/instellingen` beheert persoonlijke weergave- en releasevoorkeuren.
- `GET /api/spots/bewaard` en de routes voor bewaren gebruiken persoonlijke watchlists zodra accounts bestaan. Bij het eerste account worden bestaande spots en de globale releasevoorkeur gekopieerd.
- `GET /api/sleutels` toont alleen sleutelmetadata; `DELETE /api/sleutels/{id}` trekt een sleutel in. `POST /api/sleutels/stream/{nzbId}` maakt een sleutel die alleen `/api/stream/{nzbId}` mag openen. Het antwoord bevat de sleutel één keer.
- `POST /api/bibliotheek/herstellen` herschrijft bestaande `.strm`-bestanden met afzonderlijke streamsleutels. Nieuwe bibliotheekbestanden krijgen automatisch een beperkte streamsleutel. Streamadressen gebruiken `?sleutel=...`; bescherm de bibliotheekmap daarom als geheimhoudingsgevoelige data.

## Beveiliging en keuzes

Zonder accounts blijft de bestaande API open. Met accounts vraagt iedere andere `/api`-route een sessie, behalve endpoints voor status, aanmelden, eerste account en de plugin-kern die haar eigen plugin-token controleert. Gebruikers krijgen alleen gedeelde spot-, NZB-, stream-, download-, bibliotheek-, SABnzbd- en beschikbaarheidsroutes; overige routes zijn voor beheerders. Wijzigende browserverzoeken met een vreemde `Origin` worden geweigerd. Sleutels en sessies worden uitsluitend als SHA-256-hash opgeslagen; wachtwoorden gebruiken PBKDF2-SHA256 met 600.000 rondes.

Authenticatie heeft een eigen SQLite-database `data/gebruikers.db`. De versleutelde volledige instellingenexport bevat accountnamen, rollen, wachtwoordhashes, persoonlijke voorkeuren en watchlists. Sessies, mislukte aanmeldpogingen en spelerstokens worden niet geëxporteerd. Voor noodherstel stel je vóór het starten `NZBSTREAMER_HERSTEL_NAAM` en `NZBSTREAMER_HERSTEL_WACHTWOORD` in. De server vervangt het wachtwoord van die bestaande gebruiker, trekt diens sessies in, verwijdert de variabelen uit het serverproces en schrijft de waarden niet naar het logboek. De publieke eerste-accountroute kan na installatie geen account meer toevoegen.

De webclient kan status opvragen en vervolgens aanmelden of het eerste account aanmaken. Gebruik `credentials: "include"` voor cookie-aanvragen. De eerste accountcreatie logt niet automatisch in; daarna meldt de beheerder zich aan. Beheerschermen maken alleen `beheerder`-accounts aan; er is geen openbare registratiepagina.
