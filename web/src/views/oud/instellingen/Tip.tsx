// Vraagteken achter een instelling, met de uitleg in een tooltip.
import { OverlayTrigger, Tooltip } from 'react-bootstrap'

const TIPS: Record<string, string> = {
  bijnaam: 'Eigen naam voor deze server, alleen om hem te herkennen.',
  provider: 'Kies je aanbieder, dan worden host en poort ingevuld.',
  host: 'Het adres van de newsserver, bijvoorbeeld news.voorbeeld.nl.',
  poort: 'Met SSL meestal 563 of 443.',
  ssl: 'Versleutelt de verbinding met je provider. Laat dit aan staan.',
  gebruiker: 'De gebruikersnaam van je newsserver-abonnement.',
  wachtwoord: 'Het wachtwoord van je newsserver. Het wordt niet meer getoond na opslaan.',
  maxVerbindingen: 'Hoeveel verbindingen tegelijk. Niet meer dan je abonnement toestaat.',
  syncVerbindingen: 'Hoeveel daarvan voor het ophalen van spots; de rest is voor kijken en downloaden.',
  retentieJaren: 'Hoeveel jaar je provider berichten bewaart. Leeg als je het niet weet.',
  'snelheid-nzb': 'De NZB waarmee de snelheid wordt gemeten.',
  'achtergrond-periode': 'Hoe ver terug spots worden opgehaald bij de eerste keer.',
  'achtergrond-afbeeldingen': 'Haal afbeeldingen alvast op, zodat ze direct verschijnen.',
  'achtergrond-beschrijvingen': 'Haal beschrijvingen alvast op.',
  'achtergrond-reacties': 'Haal reacties alvast op.',
  'achtergrond-sync': 'Om de hoeveel minuten naar nieuwe spots wordt gekeken.',
  'centrale-blacklist-url': 'Adres van een gedeelde lijst met spotters die verborgen moeten worden.',
  'release-resolutie': 'Hogere resoluties worden niet als voorkeur gekozen.',
  'release-codec': 'H.265 is kleiner, H.264 speelt op meer apparaten.',
  'release-grootte': 'Grotere versies worden niet als voorkeur gekozen.',
  'eigen-wachtwoord': 'Een archiefwachtwoord dat bij afspelen of uitpakken geprobeerd mag worden.',
  'wachtwoorden-aan': 'Bewaart wachtwoorden die werken en probeert ze bij volgende releases.',
  'max-kandidaten': 'Hoeveel wachtwoorden per release hoogstens worden geprobeerd.',
  'speler-weergave': 'Waar de film moet openen.',
  'ondertitels-aan': 'Zet ondertitels direct aan als je iets afspeelt.',
  'ondertitel-standaardtaal': 'De taal die eerst wordt gekozen.',
  'metadata-aan': 'Haalt posters, cijfers en cast op bij TMDB.',
  'metadata-taal': 'Taal van titels en beschrijvingen.',
  'metadata-sleutel': 'Je persoonlijke sleutel van themoviedb.org.',
  'controle-aan': 'Controleert automatisch of releases nog beschikbaar zijn.',
  'controle-uur': 'Op welk uur van de dag de controle begint.',
  'controle-dagen': 'Hoe vaak de controle wordt herhaald.',
  'bibliotheek-map': 'Map op de computer waar NZBstreamer draait.',
  'bibliotheek-url': 'Het adres waarop Jellyfin deze server kan bereiken.',
  'bibliotheek-automatisch': 'Zet nieuwe films en afleveringen zonder klikken in de bibliotheek.',
  'bibliotheek-terugkijk': 'Hoeveel dagen terug wordt toegevoegd, en wanneer het er weer uit gaat.',
  'bibliotheek-max-per-ronde': 'Hoogste aantal titels dat in één keer wordt toegevoegd.',
  'weergave-indeling': 'Hoe het overzicht opent: grote kaarten of een lijst.',
  'weergave-per-pagina': 'Hoeveel spots in één keer worden geladen.',
  'weergave-groeperen': 'Toont meerdere versies van dezelfde titel als één spot.',
  'weergave-autoladen': 'Laadt de volgende spots vanzelf als je onderaan komt.',
  'sabnzbd-url': 'Adres van je SABnzbd, met poort.',
  'sabnzbd-sleutel': 'Te vinden in SABnzbd bij Config → General.',
  'sabnzbd-wissen': 'Verwijdert de opgeslagen sleutel bij opslaan.',
  'instellingen-export-wachtwoord': 'Hiermee wordt het bestand versleuteld. Zonder dit wachtwoord kun je het niet terugzetten.',
  'instellingen-export-herhaal': 'Nog eens hetzelfde, om typfouten te voorkomen.',
  'instellingen-import-bestand': 'Een eerder gemaakt .nzbs-bestand.',
  'instellingen-import-wachtwoord': 'Het wachtwoord dat je bij het exporteren koos.',
}

export default function Tip({ bij, uitleg }: { bij?: string; uitleg?: string }) {
  const tekst = uitleg || (bij ? TIPS[bij] : undefined)
  if (!tekst) return null
  return (
    <OverlayTrigger placement="top" overlay={<Tooltip>{tekst}</Tooltip>}>
      <span className="ms-1 align-middle text-primary" style={{ cursor: 'help' }} tabIndex={0} role="img" aria-label={tekst} onClick={(e) => e.preventDefault()}>
        <svg className="sa-icon d-inline-block m-0" style={{ width: '1rem', height: '1rem', stroke: 'currentColor' }} aria-hidden="true"><use href="/icons/sprite.svg#help-circle"></use></svg>
      </span>
    </OverlayTrigger>
  )
}
