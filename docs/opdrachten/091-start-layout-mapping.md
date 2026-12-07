# Fase 9.1 — Start-layoutmapping naar NZBstreamer

Doel: plaats dezelfde soorten bediening op herkenbare plekken als Start. Dit is een presentatielaagtaak: behoud bestaande functies, routes, API-aanroepen en permissies. Start-post/reactie publiceren en Community blijven buiten scope.

## Hoofdlayout en spotslijst

| Start-actie/onderdeel | NZBstreamer-equivalent | Gewenste plaats | Route/component | Gedrag behouden |
|---|---|---|---|---|
| Hoofdnavigatie naar spots | Spots | Eerste item in vaste linker navigatie | `App.tsx`, `#/` | Spotlijst en actuele detailroute |
| Categorieën in linker navigatie | Spotcategorieën | Vaste categorie-zijbalk direct links van resultaten, binnen Spots | `Posters.tsx` → `Zijbalk` | Hoofdcategorie en subcategorievoorkeur |
| Zoekveld | Zoeken op titel/spotter/jaar | Boven de resultaten, direct boven de filterrij | `Posters.tsx` → `zoekbalk` | Debounce, queryparameters, Escape en `/`-focus |
| Sorteren | Sorteervolgorde | Nog niet aanwezig als spotslijstbediening; toevoegen hoort bij een aparte functionele taak, daarna bij de zoek-/filterwerkbalk | `Posters.tsx` / API ondersteunt sorteerquery, UI ontbreekt | Niet doen in deze layouttaak; geen nieuwe functie/API |
| Filters en subfilters | Hoofd-/subcategorie en verfijningen | Gegroepeerd onder zoeken/sorteren, boven resultaatkaarten | `Posters.tsx` → `subFilters` | Meervoudige selectie, wissen en URL/state |
| Versies samenvoegen | Groepering van releases | Naast zoekveld/sorteeropties | `Posters.tsx` | Bestaande gegroepeerde lijst en versiekeuze |
| Zoeken wissen/afzenderfilter wissen | Filterstatus wissen | Direct bij de actieve zoek-/afzenderfilter | `Posters.tsx` | Zelfde reset van query en hashroute |
| Totaalresultaten | Spots-teller | Boven eerste resultaat, binnen resultatenkolom | `Posters.tsx` → `totaal` | Totaal en benaderingsaanduiding |
| Kaart-/lijstweergave en kaartvelden | Weergavekeuze | Bij zoek-/filterwerkbalk zodra er een lijstschermbediening bestaat; kaartvelden blijven in Instellingen → Weergave | Instellingen → Weergave | Huidige kaart/lijstvoorkeur behouden; geen nog niet bestaande bediening verzinnen |
| Ophalen/synchroniseren | Nu ophalen | Bovenaan de spotswerkruimte, zichtbaar zonder in de filtergroep te zoeken | `Posters.tsx` → `sync` | Starten, voortgang, fout en laatst bijgewerkt |
| Synchronisatiestatus | Status van spotsync | Meteen naast Nu ophalen | `Posters.tsx` → `syncInfo` | Live voortgang en aria-live |
| Naar bibliotheek/downloads/overzicht | Hoofdnavigatie | Vaste linker appnavigatie | `App.tsx` | Bestaande hashes/routes |
| Instellingen en plugins | Beheer-navigatie | Onder de werkruimte-items in linker appnavigatie; instellingen ook via tandwiel | `App.tsx` | Routes en huidige schermen |
| NZB openen | NZB-knop | Bovenbalk, als primaire globale actie | `NzbKnop.tsx` | Bestand kiezen/drop en route naar NZB-detail |
| Serverstatus | Verbindingsstatus | Bovenbalk bij globale acties | `ServerStatus` | Statusindicator en statusoverzicht |
| Hulp en instellingen | Globale hulpmiddelen | Rechts in bovenbalk | `App.tsx` | Sneltoetshulp, focusbeheer en instellingenroute |

## Spotdetail

| Start-actie/onderdeel | NZBstreamer-equivalent | Gewenste plaats | Route/component | Gedrag behouden |
|---|---|---|---|---|
| Titel, categorie, waardering | Spotkop en metadata | Bovenaan detail, titel als visueel anker | `SpotDetail.tsx` | Spotmetadata, tags en ratings |
| Vorige/Volgende | Detailnavigatie | Direct bij titel/metadata; herhaal onderaan na lange inhoud | `SpotDetail.tsx`, route-state | Vorige/volgende resultaten en laden van buren |
| Sluiten/terug | Detail sluiten | Bij titelkop (terug naar lijst) | route/hash en Escape | Herstel lijstcontext; stop media indien actief |
| Afspelen | Primaire detailactie | Direct naast of onder titel/metadata, prominent | `SpotDetail.tsx` | Bestaande NZB ophalen en spelerroute |
| NZB-bestanden / downloaden / SABnzbd | Downloadacties | Gegroepeerd bij Afspelen en opnieuw bereikbaar onderaan detail | `SpotDetail.tsx` | Download, NZB-bestanden, SAB-wachtrij en meldingen |
| Beschikbaarheid | Gezondheids-/statusactie | Bij detailacties, status naast de bediening | `UsenetBeschikbaarheid` | Controle openen en status laden |
| Bibliotheek toevoegen | Bibliotheekactie | Bij detailacties en metadata | `BibliotheekKnop` | Toevoegen/verwijderen en status |
| Spotter, grootte, datum en reactiesprong | Spotmetadata | Direct onder titel/acties, compact gegroepeerd | detailmetadata | Afzenderfilter en reactiesprong |
| Blokkeer spotter | Spotbeheer | Bij afzenderinformatie, met bevestiging | `SpotDetail.tsx` | Bevestiging, optionele reden, blokkadestatus |
| Poster/afbeelding | Afbeeldingspaneel | Naast beschrijving/metadata | detailafbeelding | Originele afbeelding en externe terugval |
| Beschrijving, NFO, bestanden | Detailtabs/secties | Onder de kop; lange informatie in duidelijke secties | detailcomponenten | Laden, lege/foutstatus en bestandsbediening |
| Andere versies | Versiekeuze | Bij titel/metadata of direct onder beschrijving | `SpotDetail.tsx` | Huidige versie markeren en andere spot openen |
| Trailer, Steam-galerij, muziek | Media-/metadataonderdelen | Binnen beschrijving/metadata; geen los globale navigatie-item | detailcomponenten | Bestaande controls en toetsenbordbediening |
| Reacties lezen en blokkeren | Reactiesectie | Onder detailinhoud, teller/sprong bij spotmetadata | reactiecomponenten | Alleen lezen/beheer; publicatie blijft buiten scope |
| Meer zoals dit / externe links | Gerelateerde/externe metadata | Onderaan metadata of detailsectie | detailcomponenten | Veilige externe links en spotnavigatie |
| Navigatie herhalen | Vorige/Volgende | Detailvoet na reacties/bestanden | `SpotDetail.tsx` | Dezelfde route/state als kopbediening |

## Wireframe-doel

```text
┌ globale bovenbalk: NZBstreamer | NZB openen | serverstatus | hulp | instellingen ┐
├ appnavigatie ┬ spotswerkruimte: synchronisatiestatus + Nu ophalen ────────────────┤
│ Spots        │ zoeken | sorteren | lijst/kaarten | versies samenvoegen            │
│ Bibliotheek  │ filters / actieve filters                                         │
│ Downloads    ├ categorieën ┬ totaal + spotkaarten/lijst                           │
│ Overzicht    │             │                                                      │
│ Plugins      │             │                                                      │
│ Instellingen │             │                                                      │
└──────────────┴─────────────┴──────────────────────────────────────────────────────┘

Spotdetail: [Terug/Vorige] Titel + waardering [Volgende] [Afspelen]
            download-/beschikbaarheids-/bibliotheekacties bij metadata
            beschrijving, bestanden, versies, NFO en reacties
            detailvoet: [Vorige] [NZB/downloadacties] [Volgende]
```

## Implementatie in deze stap

- Zoekveld en subfilters staan nu in de resultatenkolom naast de categorie-zijbalk; categorieën blijven op hun vaste positie.
- Synchronisatiestatus blijft direct naast de knop Nu ophalen.
- Alleen DOM-volgorde/plaatsing en bijbehorende CSS zijn aangepast; API- en filterlogica zijn ongewijzigd.
- Spotdetailacties, beschikbaarheidsstatus en bibliotheekknop staan nu bij de spotmetadata boven de beschrijving.
- Sorteerbediening en inline kaart/lijstkeuze ontbreken in de huidige spotslijst; dit document neemt die niet stilzwijgend als bestaande functionaliteit aan.
- Vorige/Volgende bestaat op de filmdetailroute al boven en onder de inhoud; spotdetail heeft geen lijstbuur-state en krijgt daarom geen nieuwe navigatiefunctie in deze layoutstap.
