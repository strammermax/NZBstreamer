# 064 - Zelf aanmelden en inloggen met Google

## Doel
Mensen kunnen zelf een account aanvragen, met e-mail en wachtwoord of met Google. De beheerder keurt het goed.

## Waar het wel en niet geldt
- Alleen bij **meerdere gebruikers**. Bij een enkele gebruiker is er niets van te zien.
- Eerste doel: een server die bereikbaar is op `https://xxx.domein.nl`, achter een reverse proxy.
- Niet in deze opdracht: IP-adres in huis of device-code, Telegram, Cloudflare Turnstile, land.

## Instellingen (alleen beheerder)
- "Zelf aanmelden toestaan": standaard uit.
- "Openbaar adres": `https://xxx.domein.nl`. De redirect-URI wordt hieruit gemaakt, nooit uit de Host- of X-Forwarded-header.
- Google client-ID en client-geheim. Het geheim gaat versleuteld in de opslag (Kluis), komt nooit terug naar de client en staat nooit in het logboek.
- Toon de redirect-URI die de beheerder bij Google moet invullen, met korte uitleg in gewone taal.
- De redirect-URI is vast: `<openbaar adres>/api/aanmelden/google/terug`.

## Aanmeldscherm
- Tabbladen "Inloggen" en "Aanmelden". "Aanmelden" alleen als zelf aanmelden aan staat.
- Aanmelden: e-mail, gebruikersnaam, wachtwoord.
- "Inloggen met Google" / "Aanmelden met Google" alleen als Google volledig is ingesteld.
- Inloggen met naam en wachtwoord blijft altijd werken.

## Goedkeuring
- Een nieuw account heeft status "wacht op goedkeuring" en krijgt geen sessie en geen API-toegang.
- Bij Gebruikers: lijst met aanvragen, met Goedkeuren en Weigeren. De beheerder krijgt een melding.
- Een goedgekeurd account heeft de rol "gebruiker", nooit beheerder.
- De beheerder kan ook zelf een e-mailadres toevoegen; dat mag meteen met Google inloggen.

## Veiligheid
- OpenID Connect, authorization code flow met PKCE, `state` en `nonce`, scopes `openid email profile`.
- Controleer van het ID-token: handtekening, uitgever, doelgroep, vervaltijd, nonce en `email_verified`.
- Koppel een Google-account op `sub`. Koppel niet automatisch aan een bestaand account alleen omdat het e-mailadres gelijk is: een zelf getypt adres is niet gecontroleerd. De ingelogde gebruiker koppelt zelf, of de beheerder bevestigt.
- Begrens het aantal aanmeldingen en openstaande aanvragen. Geef geen antwoord waaruit blijkt of een adres al bestaat.
- Geen tokens in adressen van de webclient, localStorage of logboek.
- Bestaande accounts en API-sleutels blijven werken na de databasewijziging.

## Techniek
- Moet werken met Native AOT; DTO's in ServerJson. Geen zwaar pakket als `HttpClient` en .NET-cryptografie volstaan.

## Testen
- Tests met een nep-Google (eigen sleutel): geslaagd inloggen, verkeerde state, nonce, doelgroep, verlopen token, niet-geverifieerd e-mailadres.
- Wachtende en geweigerde accounts krijgen nergens toegang; zelf aanmelden uit geeft een weigering.
- Webtests voor de tabbladen en de zichtbaarheid van de Google-knop.
- Een echte test met Google doet de eigenaar zelf; noteer de stappen in `docs/`.
