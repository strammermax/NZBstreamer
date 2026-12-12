# 075 - Jellyfin-plugin `JellyfinNZBReciever`: eerste opzet

Nieuw, los traject (zie `docs/nog-te-doen.md` regel 82). Doel: een eigen Jellyfin-plugin die
binnen Jellyfin draait en NZBstreamer als bron kan doorzoeken/tonen — het spiegelbeeld van de
bestaande `plugin-jellystreamer` (die serverkant levert al een Jellyfin-compatibele
streaminglbibliotheek; deze plugin is de kant die *in* Jellyfin zelf draait).

Dit is een groot traject; deze opdracht is alleen de **eerste, afgebakende stap**: het
pluginskelet opzetten en compileerbaar/laadbaar krijgen in Jellyfin, nog zonder de echte
NZBstreamer-koppeling. Ga niet verder dan hieronder beschreven zonder tussentijds verslag.

## Context

- **Referentie/skelet**: `D:\Project\Start-plugin\src\StartJellyfinStreamer` (private repo, lokaal
  aanwezig op deze machine). Dit is een werkende Jellyfin-plugin voor het Start-project — gebruik
  de pluginstructuur, SDK-gebruik, instellingenscherm en buildscripts als uitgangspunt.
- **Niet API-compatibel**: `StartJellyfinStreamer` praat met Start's eigen Python-API
  (`/api/video/zoek`, `/api/video/toevoegen`, `/api/video/serie_toevoegen`, `/api/poster`,
  `/api/video/eigen`) en werkt via `.strm`-bestanden + Jellyfin-bibliotheekscan. NZBstreamer werkt
  heel anders: `/api/spots`, directe RAR/NZB-streaming, **geen** `.strm`-bestanden. De hele laag
  die de backend aanspreekt moet dus later herschreven worden tegen NZBstreamer's eigen API — dat
  gebeurt niet in deze eerste stap.
- **Nieuwe, aparte repo**: `JellyfinNZBReciever` (niet de NZBstreamer-monorepo, niet
  `StartJellyfinStreamer` zelf hernoemen/aanpassen — die blijft ongewijzigd staan totdat de nieuwe
  plugin werkt en Start gearchiveerd kan worden).

## Stap 1 van dit traject

1. Maak lokaal een nieuwe mapstructuur `D:\Project\JellyfinNZBReciever` (nog geen GitHub-repo
   aanmaken — dat doet de eigenaar/Claude zelf wanneer de code er klaar voor is).
2. Zet daarin een werkend Jellyfin-pluginskelet op (project/csproj, manifest, build-script),
   gebaseerd op de structuur van `StartJellyfinStreamer`, maar met eigen naam/namespace
   (`JellyfinNZBReciever` i.p.v. `StartJellyfinStreamer`), eigen plugin-GUID, en een kale
   instellingenpagina (nog zonder echte velden).
3. Geen NZBstreamer-koppeling bouwen in deze stap — geen `/api/spots`-aanroepen, geen
   streaminglogica. Dat komt in een vervolgopdracht, zodra dit skelet compileert en als plugin in
   een lokale Jellyfin-instantie laadt (of, als een echte Jellyfin-instantie hier niet beschikbaar
   is om te testen, in elk geval compileert en het manifest geldig is volgens Jellyfin's
   pluginschema).
4. Schrijf een korte eigen README.md in die nieuwe map: wat de plugin wordt, de API-verschillen
   met Start hierboven, en wat de volgende stap is (de echte NZBstreamer-koppeling).

## Niet in deze opdracht

- De echte koppeling met NZBstreamer's `/api/spots` en streaming-endpoints.
- Een GitHub-repo aanmaken of iets pushen — dit blijft lokaal tot de eigenaar besluit het apart te
  publiceren.
- Het distributiemanifest (vergelijkbaar met `strammermax/jellyfin-plugins`) — komt later.
- `StartJellyfinStreamer` aanpassen of verwijderen.

## Verslag

Beschrijf in `docs/opdrachten/075-verslag.md` (in de NZBstreamer-repo, ook al staat de code zelf
in `D:\Project\JellyfinNZBReciever`) wat er is opgezet, of het compileert/laadt, en wat de
concrete volgende stap is voor de echte API-koppeling.
