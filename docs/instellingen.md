# Instellingen — eisen (afgeleid van wat Start biedt)

Bron: functionaliteit van Start (Loek) als inspiratie, **geen code of teksten overgenomen**. Per instelling: waar hij
hoort in de server/client-opzet en of hij van toepassing is.

Legenda: **S** = server (headless, opgeslagen op de server) · **C** = client (per browser/apparaat) ·
**D** = alleen desktop-client · ✗ = vervalt

## 1. Verbindingen (Usenet) — belangrijkste

| Instelling | Waar | Opmerking |
|---|---|---|
| Newsserver (host), poort | S | Alleen versleuteld (SSL/TLS, standaard 563); geen poort 119 zonder TLS |
| Gebruikersnaam, wachtwoord | S | Wachtwoord nooit terug naar de client sturen, nooit in logs; alleen "ingesteld ja/nee" |
| **Test newsserver** | S | Verbindt, logt in, meldt: ok / fout + code (bijv. 481) / tijd |
| Maximum verbindingen van je abonnement | S | Bovengrens voor alles samen |
| Verbindingen voor **synchroniseren** (spots/reacties) | S | 1–4; vaste pool |
| Verbindingen voor **streamen/downloaden** | S | Alleen open tijdens gebruik, daarna sluiten; sync + stream ≤ maximum |
| Retentie van de provider (jaren) | S | Bepaalt hoe ver de sync terug kan; leeg = onbekend |
| Meerdere newsservers (backup/fill) | S | **Nieuw t.o.v. Start**, later: tweede server voor ontbrekende artikelen (430) |

Ontwerp: één `NntpInstellingen` per newsserver; twee `NntpPool`-instanties (sync, stream) die samen het maximum bewaken.

## 2. Synchroniseren en opslag

| Instelling | Waar | Opmerking |
|---|---|---|
| Periode historie (uren … jaren, of alles binnen retentie) | S | Bepaalt sync én welke posters/details vooraf worden opgehaald |
| Vooraf ophalen: posters, beschrijvingen/NFO, reacties | S | Elk aan/uit |
| Slaapstand: achtergrondtaken pauzeren na X uur zonder gebruik | S | Voor een thuisserver die mag slapen |
| Database leegmaken (wordt opnieuw opgebouwd) | S | Met bevestiging |
| Instellingen exporteren/importeren | S | Exportbestand bevat geheimen: waarschuwen, eventueel versleutelen |

## 3. Filters en veiligheid

| Instelling | Waar | Opmerking |
|---|---|---|
| Centrale blacklist (spam/malware) | S | Bij opstarten verversen + knop "Nu bijwerken" |
| Persoonlijk geblokkeerde afzenders | S | Lijst met deblokkeren |
| Spots met .exe verbergen (behalve Apps/Spellen) | S | |

## 4. Weergave (per client)

| Instelling | Waar | Opmerking |
|---|---|---|
| **Hoofdcategorieën zichtbaar** (Films, Series, Muziek, Spellen, Apps, Boeken, Erotiek) | C | "Alles" altijd aan |
| Volgorde van categorieën (slepen) + standaard herstellen | C | |
| **Subcategorieën**: tonen ja/nee, plek (boven / uitklappen in zijbalk) | C | |
| **Subfilters per categorie** aan/uit (+ alles aan / alles uit) | C | Lijst subcategorieën komt van de server |
| Zichtbaar op kaarten: categorie-icoon, IMDb-cijfer, reacties, omvang, afzender, datum, downloadknoppen | C | |
| Downloadknoppen: SAB / NZB / beide / geen; knop "Streamen" | C | Streamen is bij ons de hoofdknop |
| Lange reacties inkorten na N regels | C | |
| Bureaubladmeldingen bij nieuwe spots (+ per categorie) | C | Browsermeldingen; desktop: Windows-meldingen |
| Thema (licht/donker), breedte scrollbalk | C | Later; eerst één sober donker thema |
| Knoppen in de bovenbalk kiezen / "Studio"-indeling | ✗ | Niet in de eerste versie (houd het sober) |
| Bewegende effecten rond nieuwe spots | ✗ | Past niet bij "sober" |

## 5. Downloaden (naast streamen)

| Instelling | Waar | Opmerking |
|---|---|---|
| SABnzbd-koppeling: URL, API-sleutel, Test | S | API-sleutel als geheim behandelen |
| Map voor NZB-bestanden | S | |
| Map voor directe downloads | S | |

## 6. Opstarten en afsluiten — wat is van toepassing?

| Instelling in Start | NZBstreamer | Waar |
|---|---|---|
| Terminal verbergen in het systeemvak | ✗ — server is een dienst (systemd/Docker/Windows-dienst) | – |
| Kruisje verbergt naar systeemvak | ✓ alleen desktop-client | D |
| In browser openen i.p.v. eigen venster | ✓ desktop-client: "open in browser"-knop | D |
| Snelkoppelingen (Startmenu, bureaublad) | ✓ installatieprogramma van de desktop-client | D |
| Server afsluiten als de laatste tab sluit | ✗ — server blijft draaien; alleen desktop met **ingebouwde** server: "server stoppen bij afsluiten" | D |
| Alleen bereikbaar vanaf deze computer (127.0.0.1) | ✓ bind-adres (standaard: hele netwerk in Docker/LXC, 127.0.0.1 bij ingebouwde desktopserver) | S |
| Poort (standaard + vrije poort zoeken) | ✓ standaard 8100; geen automatisch wisselen bij een dienst (voorspelbaar adres) | S |
| Toegang via hostnaam / reverse proxy | ✓ toegestane hostnamen (zoals `allowed_hosts`) | S |
| Slaapstand | ✓ zie §2 | S |

## 7. Plugins

| Instelling | Waar | Opmerking |
|---|---|---|
| Lijst geïnstalleerde plugins: naam, versie, aan/uit | S | Uit `plugins/<id>/plugin.json` |
| Instellingen per plugin | S | Plugin levert een schema (velden, types, standaard); de client tekent het formulier — geen HTML van de plugin nodig |
| Installeren / bijwerken / verwijderen | S | Uit een pluginlijst (repository-URL), zoals Jellyfin; handtekening of checksum controleren |
| Uitleg per plugin (ⓘ) | C | Markdown uit de plugin |
| Status / fouten per plugin | S | Laatste fout + "herstarten" |

## Opslag en API (ontwerp)

- Server: `settings.json` in de datamap (geheimen apart in `secrets.json`, rechten 600). Nooit geheimen in API-antwoorden.
- Client-weergave: per gebruiker op de server (als er accounts komen), anders in `localStorage`.
- API: `GET/PUT /api/instellingen/{groep}`, `POST /api/instellingen/verbindingen/test`, `GET /api/plugins`, `PUT /api/plugins/{id}`.
- Webclient: Instellingen-scherm met dezelfde groepen als hierboven (tabbladen: Verbindingen, Synchroniseren, Filters, Weergave, Downloaden, Server, Plugins).
