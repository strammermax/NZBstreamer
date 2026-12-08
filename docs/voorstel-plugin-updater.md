# Voorstel: ondertekende pluginupdates

## Doel

Beheerders kunnen beschikbare pluginupdates controleren en per plugin installeren. Automatisch installeren staat
standaard uit; een update geeft eerst een melding met versie, wijzigingen en herstartvereiste.

## Voorgestelde stroom

1. De server leest een vaste update-index via HTTPS. De index vermeldt plugin-id, versie, ondersteunde platformen,
   downloadgrootte, SHA-256, URL, releaseopmerkingen en handtekening.
2. De index en het ZIP-bestand worden geverifieerd met Ed25519. De publieke hoofdsleutel zit in de serverrelease;
   releasesleutels mogen worden geroteerd met een update die door de vorige sleutel is ondertekend.
3. De server controleert plugin-id en manifest, pakt uit naar een tijdelijke map en wisselt atomisch. Bestaande
   bestanden blijven staan als verificatie of installatie mislukt.
4. Plugininstellingen blijven bewaard. Downgraden kan alleen via het bestaande handmatige beheer.
5. Een periodieke controle maakt een melding. Automatische installatie vereist een expliciete beheerderinstelling,
   blijft standaard uit en wacht tot de plugin veilig kan worden herstart.

## Grenzen en beveiliging

- Geen installatie vanuit willekeurige GitHub-repositories of manifest-URL's.
- TLS, handtekening én hash worden gecontroleerd; de hash alleen is geen vertrouwensanker.
- Een update mag geen plugin-ID overnemen of platform/architectuur overslaan.
- Log alleen plugin-ID, versie en foutsoort; nooit tokens, secrets of ondertekende query-URL's.
- Offline beheer blijft mogelijk met de huidige ZIP-import.

## Gefaseerde uitvoering

1. Alleen handmatig controleren en tonen; metadata en signatures eerst valideren.
2. Beheerderinstemming per update, tijdelijke installatie en rollback bij fout.
3. Opt-in automatische installatie, pas na praktijkervaring met stap 2.

## Open keuzes vóór implementatie

- Wie beheert het updatekanaal en de ondertekeningssleutel, en waar worden index en ZIP's gehost?
- Welke platformen en architectures vallen onder automatische updates?
- Is een beheerderaccount verplicht wanneer accounts uitstaan?
- Welke sleutelrotatie- en intrekkingsprocedure is acceptabel?

Dit document is een voorstel; er is geen updateclient, sleutel of externe dienst aangemaakt.
