# Voorstel: zoeken op acteur

## Doel

Een gebruiker kan spots zoeken op titel, spotter, jaar of acteur, met dezelfde URL-herstel- en pagineringregels als
de bestaande zoekfilters.

## Voorstel

- Voeg `acteur` toe aan `veld` van `GET /api/spots`; de zoekterm blijft `q` en wordt als voorvoegsel/naamzoekopdracht
  behandeld volgens het bestaande zoekcontract.
- Zoek alleen metadata die al lokaal aan de spot gekoppeld is. Een nieuwe TMDB-opvraag per zoekterm zou traag zijn,
  rate limits verbruiken en externe afhankelijkheid tijdens het browsen veroorzaken.
- Voeg bij metadata-opslag de castnamen toe aan het cache-item. Bestaande cache-items worden pas verrijkt wanneer ze
  opnieuw worden opgehaald; geen volledige onverwachte TMDB-scan.
- Normaliseer hoofdletters, accenten en dubbele spaties gelijk aan de bestaande spotindex. Een match op één castnaam
  volstaat; sortering, jaar, categorie, bewaard en paginering blijven onafhankelijk toepasbaar.
- Toon in de webclient een keuze `Alles / Titel / Spotter / Acteur`; de gekozen filter staat in de URL en reset de
  pagina naar 1. Er verschijnt geen castnaam als de metadata ontbreekt.

## Kosten en grenzen

De zoekindex groeit met castnamen. Begrens het aantal opgeslagen namen per titel en maak indexering atomair met de
bestaande metadataopslag. De functie werkt alleen voor titels met opgehaalde metadata en een geconfigureerde TMDB-sleutel.

## Open keuzes vóór implementatie

- Hoeveel castleden indexeren: voorstel maximaal 10 hoofdrollen.
- Moet acteur zoeken standaard uitsluitend op hoofdrollen zoeken, of ook op bijrollen?
- Is een aparte filtersleutel `acteur` duidelijker dan `veld=acteur`?

Dit document is een voorstel; er zijn geen API- of schermwijzigingen uitgevoerd.
