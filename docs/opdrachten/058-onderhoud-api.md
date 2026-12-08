# API-vormen: persoonlijke zoekprofielen en wissen

## Persoonlijke filterprofielen

- `GET /api/ik/filters` → `{ actiefId, profielen: [{ id, naam, categorie, sub, poster, veld, jaar, sorteer, oplopend, minimumCijfer }] }`.
- `PUT /api/ik/filters` vervangt uitsluitend de aangemelde gebruiker z'n profielverzameling; body bevat dezelfde vorm.
- `profielen` maximaal 30; `id` is per gebruiker uniek; `naam` 1–60 tekens. Filtervelden volgen `GET /api/spots`; minimumCijfer 0–10.
- Een geselecteerd profiel wordt als gewone zoekparameters meegestuurd. `actiefId` is voorkeur, geen autorisatie.

## Cache- en spotdatabase wissen

- `GET /api/onderhoud/wissen` → `{ spots: { bytes, items }, afbeeldingen: { bytes, items } }`.
- `POST /api/onderhoud/wissen` body `{ onderdelen: ["spots"|"afbeeldingen"], bevestiging: "WISSEN" }`.
- Alleen beheerders; ontbrekende of onjuiste bevestiging geeft `400 { melding }`. Lege `onderdelen` is ongeldig.
- Antwoord `200 { gewist: [...], waarschuwing }`. Wis spots en afbeeldingen onafhankelijk. NZB-downloads, wachtwoorden,
  gebruikers, instellingen, plugindata en meldingen worden niet geraakt. Spots wissen leegt de index/cache/tabellen en
  reset sync-cursors zodat opnieuw synchroniseren mogelijk is.
- Gebruik geen pad uit de aanvraag. De handler wist alleen vooraf bepaalde databasetabellen en inhoud van de eigen
  afbeeldingscachemap. Geen databasebestand unlinken terwijl SQLite open is.

Beide routes antwoorden als DTO's die in de Native AOT-context staan. Dit document legt alleen het contract vast;
de client vraagt voor wissen expliciet de bevestigingstekst en toont de aantallen vóór de actie.
