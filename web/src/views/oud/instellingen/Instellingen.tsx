import KaartPluginKnoppen from './KaartPluginKnoppen'
import Tip from './Tip'
import ComponentCard from '@/components/ComponentCard'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, useSyncExternalStore, type FormEvent, type ReactNode } from 'react'
import { INSTELLINGEN_TABS, type InstellingenTab } from './tabs'
import { verbindingenApi, VeldenFout, type SnelheidMeting, type Verbindingen, type VerbindingenWijziging, type VerbindingsTest } from '../../../api/verbindingen'
import { leesRecenteNzbs, type RecenteNzb } from '../../../api/recenteNzbs'
import { api, ApiFout } from '../../../api/client'
import type { AchtergrondInstellingen, BibliotheekInstellingen, Blacklist, ControleInstellingen, DownloadMapInstellingen, MetadataInstellingen, ReleaseVoorkeur, SabnzbdInstellingen, ServerUpdates as ServerUpdatesGegevens, ServerUpdateStatus, WachtwoordInstellingen } from '../../../api/typen'
import styles from './Instellingen.module.css'
import { bewaarLaadschermTransparantie, bewaarSpelerWeergave, leesLaadschermTransparantie, leesSpelerWeergave } from '../../speler/components/spelerWeergave'
import { externeSpelers, useSpelerKeuze, systeem, SYSTEMEN } from '../../speler/components/externeSpelers'
import { CATEGORIEEN } from '../../spots/filterState/categorieen'
import { CATEGORIE_SUBCODE, STANDAARD_WEERGAVE, leesWeergave, schrijfWeergave, type Hoofdcategorie, type SpotWeergaveInstellingen } from '../../spots/filterState/weergaveInstellingen'
import { bewaarOndertitelVoorkeur, leesOndertitelVoorkeur } from '../../../onderdelen/voorkeuren'
import Filterprofielen from './Filterprofielen'
import Onderhoud from './Onderhoud'
import WensMeldingen from './WensMeldingen'
import { useAanmelding } from '../../../onderdelen/aanmelding'
import { bewaarVensterMaten, leesVensterMaten, type VensterMaten } from '../../speler/components/vensterMaat'
import ServerMapKiezer from '@/onderdelen/ServerMapKiezer'
import MeilisearchForm from './MeilisearchForm'

const queryKey = ['instellingen', 'verbindingen'] as const
const getalvelden = [
  { naam: 'poort', label: 'Poort', min: 1, max: 65535 },
  { naam: 'maxVerbindingen', label: 'Maximum verbindingen', min: 1 },
  { naam: 'syncVerbindingen', label: 'Verbindingen voor synchroniseren', min: 1, max: 4 },
  { naam: 'retentieJaren', label: 'Retentie in jaren', min: 0 },
] as const
const nntpPresets = [
  ['5 Euro Usenet', 'reader.5eurousenet.com', 563], ['Agent Usenet Service', 'news.forteinc.com', 563], ['Astraweb EU', 'ssl-eu.astraweb.com', 563], ['Astraweb US', 'ssl-us.astraweb.com', 563],
  ['Blocknews', 'eunews.blocknews.net', 563], ['Bulknews EU', 'news.bulknews.eu', 563], ['Cheapnews block', 'block.cheapnews.eu', 563], ['Cheapnews flat', 'news.cheapnews.eu', 563],
  ['EasyNews', 'secure.news.easynews.com', 563], ['EasyNews EU', 'secure-eu.news.easynews.com', 563], ['EasyNews US', 'secure-us.news.easynews.com', 563], ['EasyUsenet', 'reader.easyusenet.nl', 563], ['Eweka', 'news.eweka.nl', 563], ['Eweka poort 443', 'news.eweka.nl', 443],
  ['Extreme Usenet', 'reader.extremeusenet.nl', 563], ['Giganews EU', 'news-europe.giganews.com', 563], ['Giganews', 'news.giganews.com', 563], ['Hitnews', 'ssl.hitnews.com', 563], ['I-Telligent Usenet', 'news.i-telligent.com', 563],
  ['Newsgroup Ninja NL', 'news-nl.newsgroup.ninja', 563], ['Newsgroup Ninja US', 'news-us.newsgroup.ninja', 563], ['NewsDemon', 'news.newsdemon.com', 563], ['NewsDemon NL', 'nl.newsdemon.com', 563], ['NewsDemon US', 'us.newsdemon.com', 563],
  ['NewsGrabber', 'news.newsgrabber.nl', 563], ['Newshosting', 'news.newshosting.com', 563], ['Newsleecher EU', 'eu.newsleecher.com', 563], ['Newsleecher US', 'us.newsleecher.com', 563], ['NewsXS', 'reader2.newsxs.nl', 563],
  ['Pure Usenet', 'news.pureusenet.nl', 563], ['Supernews', 'news.supernews.com', 563], ['SnelNL EU', 'ssl-news.snelnl.com', 563], ['SnelNL', 'ssl-news2.snelnl.com', 563], ['Sunny Usenet', 'news.sunnyusenet.com', 563],
  ['Tweaknews EU', 'news.tweaknews.eu', 563], ['Tweaknews NL', 'news.tweaknews.nl', 563], ['UsenetBucket', 'reader.usenetbucket.com', 563], ['Usenet Discounter', 'reader.usenetdiscounter.com', 563], ['UsenetFarm EU', 'news.usenetfarm.eu', 563], ['UsenetFarm', 'news.usenet.farm', 563],
  ['Usenet.nl', 'news1.usenet.nl', 563], ['Usenet4u', 'news4.usenet4u.nl', 563], ['UsenetServer', 'secure.usenetserver.com', 563], ['ViperNews', 'news.vipernews.com', 563], ['XLned', 'news.xlned.com', 563], ['XS News', 'reader.xsnews.nl', 563],
].map(([naam, host, poort]) => ({ naam: String(naam), host: String(host), poort: Number(poort) }))

function beginwaarden(bron: Verbindingen) {
  return {
    host: bron.host,
    poort: String(bron.poort || 563),
    ssl: bron.ssl,
    gebruiker: bron.gebruiker ?? '',
    wachtwoord: null as string | null,
    maxVerbindingen: String(bron.maxVerbindingen),
    syncVerbindingen: String(bron.syncVerbindingen),
    retentieJaren: bron.retentieJaren?.toString() ?? '',
    bijnaam: bron.bijnaam ?? 'Anoniem',
  }
}

// Het menu links kiest het onderdeel; dat staat als ?tab=… in het adres.
const abonneer = (f: () => void) => { window.addEventListener('hashchange', f); return () => window.removeEventListener('hashchange', f) }
const gekozenTab = (): InstellingenTab => {
  const gevraagd = new URLSearchParams(window.location.hash.split('?')[1] ?? '').get('tab')
  return INSTELLINGEN_TABS.find(([id]) => id === gevraagd)?.[0] ?? 'verbindingen'
}

function Paneel({ titel, children }: { titel: string; children: ReactNode }) {
  return <ComponentCard title={<h2>{titel}</h2>} toolbox zonderSluiten><div className="panel-content">{children}</div></ComponentCard>
}

function Teken({ naam }: { naam: string }) {
  return <svg className={`sa-icon ${styles.icoon}`} aria-hidden="true"><use href={`/icons/sprite.svg#${naam}`}></use></svg>
}

const ICONEN: Record<InstellingenTab, string> = {
  verbindingen: 'server', achtergrond: 'clock', geblokkeerd: 'user-x', release: 'sliders', wachtwoorden: 'key', speler: 'play-circle',
  posters: 'image', controle: 'check-circle', bibliotheek: 'archive', downloadmap: 'download', updates: 'refresh-cw', weergave: 'layout', sabnzbd: 'download', meenemen: 'package',
  filters: 'sliders', onderhoud: 'trash-2', wensmeldingen: 'bell', meilisearch: 'search',
}

// Per tabblad: wat kun je hier, en waarom zou je dat doen.
const INTRO: Record<InstellingenTab, [wat: string, waarom: string]> = {
  verbindingen: ['Hier stel je je newsserver in: het adres, je account en het aantal verbindingen. Met de snelheidstest zie je wat je haalt.', 'Zonder newsserver kan NZBstreamer geen spots ophalen, niets downloaden en niets afspelen.'],
  achtergrond: ['Hier bepaal je wat de server zelf doet: hoe vaak nieuwe spots worden opgehaald en wat alvast wordt klaargezet.', 'Vooraf laden maakt het bladeren sneller, maar kost schijfruimte en verbindingen.'],
  geblokkeerd: ['Hier zie je welke spotters je hebt geblokkeerd en kun je ze weer vrijgeven. Je kunt ook een centrale blacklist gebruiken.', 'Zo houd je spam en nepspots uit je overzicht.'],
  release: ['Hier geef je op welke versie je voorkeur heeft: resolutie, codec en maximale grootte.', 'Is een film er in meerdere versies, dan kiest NZBstreamer de versie die bij je scherm en verbinding past.'],
  wachtwoorden: ['Hier staan de wachtwoorden die eerder een archief hebben geopend. Je kunt er zelf ook toevoegen.', 'Sommige releases zijn met een wachtwoord ingepakt; zo hoef je dat niet steeds opnieuw in te typen.'],
  speler: ['Hier stel je in hoe je kijkt, waaronder of ondertitels standaard aan staan en in welke taal.', 'Dan hoef je dat niet bij elke film opnieuw te kiezen.'],
  posters: ['Hier vul je je eigen TMDB-sleutel in en zet je het ophalen van filminfo aan.', 'Daarmee krijg je posters, cijfers, genres, cast en trailers bij films en series.'],
  controle: ['Hier laat je de server controleren of releases nog compleet op Usenet staan.', 'Zo zie je vooraf of iets waarschijnlijk nog af te spelen is.'],
  bibliotheek: ['Hier kies je een map waarin NZBstreamer films en series klaarzet, met de hand of automatisch.', 'Voeg die map toe in Jellyfin en je kijkt je titels daar, zonder ze eerst te downloaden.'],
  downloadmap: ['Hier kies je waar NZBstreamer grote downloads en uitgepakte bestanden bewaart.', 'Gebruik bijvoorbeeld een externe schijf om ruimte op de opstartschijf te besparen. De server controleert of hij naar de map kan schrijven.'],
  updates: ['Hier beheers je updates van de server en de bijbehorende webclient.', 'NZBstreamer controleert GitHub-releases; updates kunnen pas automatisch worden toegepast als de server toegang heeft tot de repository.'],
  weergave: ['Hier kies je welke categorieën je ziet, of je kaarten of een lijst wilt en wat er per spot wordt getoond.', 'Zo houd je het overzicht rustig en zie je alleen wat jou interesseert. Dit geldt per apparaat.'],
  sabnzbd: ['Hier koppel je een eigen SABnzbd-installatie met het adres en de API-sleutel.', 'Alleen nodig als je downloads door SABnzbd wilt laten doen; NZBstreamer heeft ook een eigen downloader (DDL).'],
  meenemen: ['Hier sla je je instellingen op in een versleuteld bestand en zet je ze weer terug.', 'Handig als reservekopie of bij een verhuizing naar een andere computer.'],
  filters: ['Hier bewaar je persoonlijke zoekcombinaties en pas je ze toe op de spotlijst.', 'Zo kun je met één klik terug naar je vaste zoekfilters.'],
  onderhoud: ['Hier wis je gekozen delen van de spotdatabase of afbeeldingcache.', 'Je ziet eerst hoeveel ruimte en items worden geraakt; accounts en downloads blijven staan.'],
  wensmeldingen: ['Stel optionele e-mail- en Telegrammeldingen voor gevonden wensen in.', 'Deze kanalen staan standaard uit; geheimen worden op de server bewaard.'],
  meilisearch: ['Koppel optioneel een Meilisearch-server voor fuzzy search en typfoutcorrectie.', 'Als Meilisearch uitstaat of niet bereikbaar is, zoekt NZBstreamer verder met SQLite.'],
}

const naam = (tab: InstellingenTab) => INSTELLINGEN_TABS.find(([id]) => id === tab)![1]

export function Instellingen() {
  const cache = useQueryClient()
  const aanmelding = useAanmelding()
  const wizardStart = useMutation({
    mutationFn: api.installatieWizardStarten,
    onSuccess: () => {
      sessionStorage.removeItem('nzbstreamer-wizard-step')
      sessionStorage.removeItem('nzbstreamer-wizard-modus')
      cache.setQueryData(['installatie-status'], { nodig: true, accountsAan: aanmelding.data?.accountsAan ?? false })
      window.location.hash = '#/'
    },
  })
  const tab = useSyncExternalStore(abonneer, gekozenTab)
  const gezondheid = useQuery({ queryKey: ['gezondheid'], queryFn: api.gezondheid, staleTime: 5 * 60_000, retry: false })
  const query = useQuery({
    queryKey,
    queryFn: ({ signal }) => verbindingenApi.lees(signal),
    retry: false,
    refetchOnWindowFocus: false,
  })
  const achtergrond = useQuery({
    queryKey: ['instellingen', 'achtergrond'],
    queryFn: api.achtergrondInstellingen,
    enabled: tab === 'achtergrond',
    retry: false,
    refetchOnWindowFocus: false,
  })
  const geblokkeerd = useQuery({
    queryKey: ['instellingen', 'geblokkeerd'],
    queryFn: api.geblokkeerdeSpotters,
    enabled: tab === 'geblokkeerd',
    retry: false,
    refetchOnWindowFocus: false,
  })
  const release = useQuery({
    queryKey: ['instellingen', 'release'],
    queryFn: api.releaseVoorkeur,
    enabled: tab === 'release',
    retry: false,
    refetchOnWindowFocus: false,
  })
  const metadata = useQuery({ queryKey: ['instellingen', 'metadata'], queryFn: api.metadataInstellingen, enabled: tab === 'posters', retry: false, refetchOnWindowFocus: false })
  const controle = useQuery({ queryKey: ['instellingen', 'controle'], queryFn: api.controleInstellingen, enabled: tab === 'controle', retry: false, refetchOnWindowFocus: false })
  const bibliotheek = useQuery({ queryKey: ['instellingen', 'bibliotheek'], queryFn: api.bibliotheekInstellingen, enabled: tab === 'bibliotheek', retry: false, refetchOnWindowFocus: false })
  const downloadMap = useQuery({ queryKey: ['instellingen', 'downloadmap'], queryFn: api.downloadMap, enabled: tab === 'downloadmap', retry: false, refetchOnWindowFocus: false })
  const updates = useQuery({ queryKey: ['instellingen', 'updates'], queryFn: api.serverUpdates, enabled: tab === 'updates', retry: false, refetchOnWindowFocus: false })
  const sabnzbd = useQuery({ queryKey: ['instellingen', 'sabnzbd'], queryFn: api.sabnzbdInstellingen, enabled: tab === 'sabnzbd', retry: false, refetchOnWindowFocus: false })

  return (
    <main className={styles.scherm}>
      <ComponentCard title={<h2>Instellingen <span className="fw-300"><i>{naam(tab)}</i></span></h2>} toolbox zonderSluiten>
      <div className="panel-content">
        <nav aria-label="Onderdelen" className="nav nav-tabs">
          {INSTELLINGEN_TABS.map(([id, label]) => <a key={id} className={`nav-link d-flex align-items-center text-body ${tab === id ? 'active' : ''}`} aria-current={tab === id ? 'page' : undefined} href={`#/instellingen?tab=${id}`}>
            <svg className={`sa-icon me-2 ${styles.icoon}`} aria-hidden="true"><use href={`/icons/sprite.svg#${ICONEN[id]}`}></use></svg>{label}
          </a>)}
        </nav>
        <div className="border border-top-0 rounded-bottom p-3">
      <div className={`alert alert-success border-0 border-start border-4 border-success bg-success bg-opacity-10 text-body ${styles.intro}`}>
        <p className="mb-1">{INTRO[tab][0]}</p>
        <p className="mb-0"><strong>Waarom:</strong> {INTRO[tab][1]}</p>
        {gezondheid.data?.versie && <p className="small text-muted mt-2 mb-0">Serverversie: {gezondheid.data.versie}</p>}
        {(aanmelding.data?.rol === 'beheerder' || aanmelding.data?.accountsAan === false) && <div className="mt-3"><button className="btn btn-sm btn-outline-primary" type="button" disabled={wizardStart.isPending} onClick={() => wizardStart.mutate()}>{wizardStart.isPending ? 'Wizard starten…' : 'Wizard opnieuw starten'}</button>{wizardStart.error && <p className="small text-danger mt-2 mb-0" role="alert">{wizardStart.error instanceof Error ? wizardStart.error.message : 'Wizard starten is mislukt.'}</p>}</div>}
      </div>
      {tab === 'verbindingen' && <section id="verbindingen-paneel" aria-label={naam('verbindingen')} className={styles.paneel}>
        {query.isPending && <p role="status">Verbindingen laden…</p>}
        {query.isError && !query.data && (
          <div role="alert">
            <p>De verbindingsinstellingen konden niet worden geladen.</p>
            <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void query.refetch()}>Opnieuw proberen</button>
          </div>
        )}
        {query.data && <Formulier bron={query.data} bijwerken={waarden => cache.setQueryData(queryKey, waarden)} />}
      </section>}
      {tab === 'achtergrond' && <section id="achtergrond-paneel" aria-label={naam('achtergrond')} className={styles.paneel}>
        {achtergrond.isPending && <p role="status">Achtergrondinstellingen laden…</p>}
        {achtergrond.isError && !achtergrond.data && <div role="alert"><p>De achtergrondinstellingen konden niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void achtergrond.refetch()}>Opnieuw proberen</button></div>}
        {achtergrond.data && <AchtergrondFormulier bron={achtergrond.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'achtergrond'], waarden)} />}
      </section>}
      {tab === 'geblokkeerd' && <section id="geblokkeerd-paneel" aria-label={naam('geblokkeerd')} className={styles.paneel}>
        {geblokkeerd.isPending && <p role="status">Geblokkeerde spotters laden…</p>}
        {geblokkeerd.isError && !geblokkeerd.data && <div role="alert"><p>De blokkadelijst kon niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void geblokkeerd.refetch()}>Opnieuw proberen</button></div>}
        {geblokkeerd.data && <GeblokkeerdPaneel blokkades={geblokkeerd.data} />}
      </section>}
      {tab === 'release' && <section id="release-paneel" aria-label={naam('release')} className={styles.paneel}>
        {release.isPending && <p role="status">Releasevoorkeur laden…</p>}
        {release.isError && !release.data && <div role="alert"><p>De releasevoorkeur kon niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void release.refetch()}>Opnieuw proberen</button></div>}
        {release.data && <ReleasekeuzeFormulier bron={release.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'release'], waarden)} />}
      </section>}
      {tab === 'wachtwoorden' && <section id="wachtwoorden-paneel" aria-label={naam('wachtwoorden')} className={styles.paneel}><WachtwoordenPaneel /></section>}
      {tab === 'speler' && <section id="speler-paneel" aria-label={naam('speler')} className={styles.paneel}><SpelerVoorkeur /></section>}
      {tab === 'posters' && <section id="posters-paneel" aria-label={naam('posters')} className={styles.paneel}>
        {metadata.isPending && <p role="status">Posterinstellingen laden…</p>}
        {metadata.isError && !metadata.data && <div role="alert"><p>Posterinstellingen konden niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void metadata.refetch()}>Opnieuw proberen</button></div>}
        {metadata.data && <MetadataFormulier bron={metadata.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'metadata'], waarden)} />}
      </section>}
      {tab === 'controle' && <section id="controle-paneel" aria-label={naam('controle')} className={styles.paneel}>
        {controle.isPending && <p role="status">Usenet-controle laden…</p>}
        {controle.isError && !controle.data && <div role="alert"><p>Usenet-controle kon niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void controle.refetch()}>Opnieuw proberen</button></div>}
        {controle.data && <ControleFormulier bron={controle.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'controle'], waarden)} />}
      </section>}
      {tab === 'bibliotheek' && <section id="bibliotheek-paneel" aria-label={naam('bibliotheek')} className={styles.paneel}>
        {bibliotheek.isPending && <p role="status">Bibliotheekinstellingen laden…</p>}
        {bibliotheek.isError && !bibliotheek.data && <div role="alert"><p>Bibliotheekinstellingen konden niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void bibliotheek.refetch()}>Opnieuw proberen</button></div>}
        {bibliotheek.data && <BibliotheekFormulier bron={bibliotheek.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'bibliotheek'], waarden)} />}
      </section>}
      {tab === 'downloadmap' && <section id="downloadmap-paneel" aria-label={naam('downloadmap')} className={styles.paneel}>
        {downloadMap.isPending && <p role="status">Downloadmap laden…</p>}
        {downloadMap.isError && !downloadMap.data && <div role="alert"><p>De downloadmap kon niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void downloadMap.refetch()}>Opnieuw proberen</button></div>}
        {downloadMap.data && <DownloadMapForm bron={downloadMap.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'downloadmap'], waarden)} />}
      </section>}
      {tab === 'updates' && <section id="updates-paneel" aria-label={naam('updates')} className={styles.paneel}>
        {updates.isPending && <p role="status">Update-instellingen laden…</p>}
        {updates.isError && !updates.data && <div role="alert"><p>Update-instellingen konden niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void updates.refetch()}>Opnieuw proberen</button></div>}
        {updates.data && <ServerUpdatesForm bron={updates.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'updates'], waarden)} />}
      </section>}
      {tab === 'sabnzbd' && <section id="sabnzbd-paneel" aria-label={naam('sabnzbd')} className={styles.paneel}>
        {sabnzbd.isPending && <p role="status">SABnzbd-instellingen laden…</p>}
        {sabnzbd.isError && !sabnzbd.data && <div role="alert"><p>SABnzbd-instellingen konden niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void sabnzbd.refetch()}>Opnieuw proberen</button></div>}
        {sabnzbd.data && <SabnzbdFormulier bron={sabnzbd.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'sabnzbd'], waarden)} />}
      </section>}
      {tab === 'weergave' && <section id="weergave-paneel" aria-label={naam('weergave')} className={styles.paneel}><WeergaveInstellingenFormulier /></section>}
      {tab === 'meenemen' && <section id="meenemen-paneel" aria-label={naam('meenemen')} className={styles.paneel}><InstellingenMeenemen /></section>}
      {tab === 'filters' && <section id="filters-paneel" aria-label={naam('filters')} className={styles.paneel}><Filterprofielen /></section>}
      {tab === 'onderhoud' && <section id="onderhoud-paneel" aria-label={naam('onderhoud')} className={styles.paneel}><Onderhoud /></section>}
      {tab === 'wensmeldingen' && <section id="wensmeldingen-paneel" aria-label={naam('wensmeldingen')} className={styles.paneel}><WensMeldingen /></section>}
      {tab === 'meilisearch' && <section id="meilisearch-paneel" aria-label={naam('meilisearch')} className={styles.paneel}><MeilisearchForm /></section>}
        </div>
      </div>
      </ComponentCard>
    </main>
  )
}

function InstellingenMeenemen() {
  const cache = useQueryClient()
  const [exportWachtwoord, zetExportWachtwoord] = useState('')
  const [herhaal, zetHerhaal] = useState('')
  const [importWachtwoord, zetImportWachtwoord] = useState('')
  const [bestand, zetBestand] = useState<File | null>(null)
  const [melding, zetMelding] = useState('')
  const [meldingIsFout, zetMeldingIsFout] = useState(false)
  const exporteren = useMutation({
    mutationFn: api.instellingenExporteren,
    onSuccess: blob => {
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url; link.download = 'nzbstreamer-instellingen.nzbs'; link.click(); URL.revokeObjectURL(url)
      zetExportWachtwoord(''); zetHerhaal(''); zetMeldingIsFout(false); zetMelding('Instellingen geëxporteerd.')
    },
    onError: error => { zetMeldingIsFout(true); zetMelding(error instanceof Error ? error.message : 'Instellingen exporteren mislukt.') },
  })
  const importeren = useMutation({
    mutationFn: async () => api.instellingenImporteren({ wachtwoord: importWachtwoord, bestand: await bestandNaarBase64(bestand!) }),
    onSuccess: async () => {
      zetImportWachtwoord(''); zetBestand(null); zetMeldingIsFout(false); zetMelding('Instellingen geïmporteerd; instellingen opnieuw laden…')
      await cache.invalidateQueries({ queryKey: ['instellingen'], refetchType: 'all' })
    },
    onError: error => { zetMeldingIsFout(true); zetMelding(error instanceof Error ? error.message : 'Instellingen importeren mislukt.') },
  })
  const exportGeldig = exportWachtwoord.length >= 8 && exportWachtwoord === herhaal
  const importGeldig = Boolean(bestand && importWachtwoord)
  return <div className={styles.kolommen}>
    <h3 className="visually-hidden">Instellingen meenemen</h3>
    <p>Exporteer een versleutelde kopie of herstel instellingen uit een exportbestand.</p>
    <Paneel titel="Exporteren"><form className={styles.formulier} onSubmit={event => { event.preventDefault(); if (exportGeldig) exporteren.mutate(exportWachtwoord) }}>
      <h4 className="visually-hidden">Exporteren</h4>
      <label className="form-label" htmlFor="instellingen-export-wachtwoord">Wachtwoord (minimaal 8 tekens)<Tip bij="instellingen-export-wachtwoord" /></label>
      <div className="input-group"><span className="input-group-text"><Teken naam="lock" /></span><input className="form-control" id="instellingen-export-wachtwoord" type="password" autoComplete="new-password" value={exportWachtwoord} onChange={event => zetExportWachtwoord(event.target.value)} /></div>
      <label className="form-label" htmlFor="instellingen-export-herhaal">Herhaal wachtwoord<Tip bij="instellingen-export-herhaal" /></label>
      <div className="input-group"><span className="input-group-text"><Teken naam="lock" /></span><input className="form-control" id="instellingen-export-herhaal" type="password" autoComplete="new-password" value={herhaal} onChange={event => zetHerhaal(event.target.value)} /></div>
      <button className="btn btn-primary" type="submit" disabled={!exportGeldig || exporteren.isPending}>{exporteren.isPending ? 'Exporteren…' : 'Instellingen exporteren'}</button>
    </form></Paneel>
    <Paneel titel="Importeren"><form className={styles.formulier} onSubmit={event => { event.preventDefault(); if (bestand && importGeldig && window.confirm('Dit overschrijft de instellingen. Doorgaan?')) importeren.mutate() }}>
      <h4 className="visually-hidden">Importeren</h4>
      <label className="form-label" htmlFor="instellingen-import-bestand">Exportbestand<Tip bij="instellingen-import-bestand" /></label>
      <input className="form-control" id="instellingen-import-bestand" type="file" accept=".nzbs" onChange={event => zetBestand(event.target.files?.[0] ?? null)} />
      <label className="form-label" htmlFor="instellingen-import-wachtwoord">Wachtwoord<Tip bij="instellingen-import-wachtwoord" /></label>
      <div className="input-group"><span className="input-group-text"><Teken naam="lock" /></span><input className="form-control" id="instellingen-import-wachtwoord" type="password" autoComplete="new-password" value={importWachtwoord} onChange={event => zetImportWachtwoord(event.target.value)} /></div>
      <button className="btn btn-primary" type="submit" disabled={!importGeldig || importeren.isPending}>{importeren.isPending ? 'Importeren…' : 'Instellingen importeren'}</button>
    </form></Paneel>
    {melding && <p role={meldingIsFout ? 'alert' : 'status'}>{melding}</p>}
  </div>
}

function bestandNaarBase64(bestand: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const lezer = new FileReader()
    lezer.onerror = () => reject(new Error('Het exportbestand kon niet worden gelezen.'))
    lezer.onload = () => { const resultaat = String(lezer.result ?? ''); const komma = resultaat.indexOf(','); if (komma < 0) reject(new Error('Het exportbestand heeft geen geldige inhoud.')); else resolve(resultaat.slice(komma + 1)) }
    lezer.readAsDataURL(bestand)
  })
}

function SpelerVoorkeur() {
  const [weergave, zetWeergave] = useState(leesSpelerWeergave)
  const [laadTransparantie, zetLaadTransparantie] = useState(leesLaadschermTransparantie)
  const [maten, zetMaten] = useState(leesVensterMaten)
  const { keuze, zet: zetKeuze, fout: keuzeFout } = useSpelerKeuze()
  const spelers = externeSpelers(keuze)
  const [ondertitels, zetOndertitels] = useState(leesOndertitelVoorkeur)
  const wijzigOndertitels = (nieuw: ReturnType<typeof leesOndertitelVoorkeur>) => { zetOndertitels(nieuw); bewaarOndertitelVoorkeur(nieuw) }
  const wijzigMaat = (naam: keyof VensterMaten, waarde: number) => zetMaten(huidig => { const nieuw = { ...huidig, [naam]: waarde }; bewaarVensterMaten(nieuw); return nieuw })
  return <div className={styles.kolommen}>
    <Paneel titel="Waar speelt de film?"><div className={styles.formulier}>
    <h3 className="visually-hidden">Waar speelt de film?</h3>
    <label className="form-label" htmlFor="speler-weergave">Weergave<Tip bij="speler-weergave" /></label>{' '}
    <select className="form-select" id="speler-weergave" value={weergave} onChange={e => { const waarde = e.target.value as Parameters<typeof bewaarSpelerWeergave>[0]; zetWeergave(waarde); bewaarSpelerWeergave(waarde) }}>
      <option value="pagina">In de pagina</option><option value="popup">Pop-up over de pagina</option><option value="venster">Nieuw venster</option><option value="tabblad">Nieuw tabblad</option>
    </select>
    <p>Je keuze wordt op dit apparaat bewaard.</p>
    </div></Paneel>
      <Paneel titel="Formaat speler en lezer"><div className={styles.formulier}>
        <label className="form-label" htmlFor="speler-formaat">Videospeler: {maten.speler}% van het scherm</label>
        <input id="speler-formaat" className="form-range" type="range" min="50" max="100" step="5" value={maten.speler} onChange={e => wijzigMaat('speler', Number(e.target.value))} />
        <label className="form-label" htmlFor="lezer-formaat">Boekenlezer: {maten.lezer}% van het scherm</label>
        <input id="lezer-formaat" className="form-range" type="range" min="50" max="100" step="5" value={maten.lezer} onChange={e => wijzigMaat('lezer', Number(e.target.value))} />
        <label className="form-label" htmlFor="speler-laadscherm-transparantie">Transparantie laadscherm: {laadTransparantie}%</label>
        <input id="speler-laadscherm-transparantie" className="form-range" type="range" min="0" max="85" step="5" value={laadTransparantie} onChange={e => { const waarde = Number(e.target.value); zetLaadTransparantie(waarde); bewaarLaadschermTransparantie(waarde) }} />
        <p>Wijzigingen gelden bij de volgende keer openen. 100% gebruikt het hele scherm.</p>
      </div></Paneel>
      <Paneel titel="Ondertitels"><div className={styles.formulier}><h3 className="visually-hidden">Ondertitels</h3>
    <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={ondertitels.aan} onChange={e => wijzigOndertitels({ aan: e.target.checked, taal: e.target.checked ? ondertitels.taal === 'uit' ? 'nl' : ondertitels.taal : 'uit' })} /></span> Ondertitels standaard aan<Tip bij="ondertitels-aan" /></label>
    <label className="form-label" htmlFor="ondertitel-standaardtaal">Standaardtaal ondertitels<Tip bij="ondertitel-standaardtaal" /></label>
    <select className="form-select" id="ondertitel-standaardtaal" value={ondertitels.taal} onChange={e => { const taal = e.target.value as 'nl' | 'en' | 'uit'; wijzigOndertitels({ aan: taal !== 'uit', taal }) }}>
      <option value="nl">Nederlands</option><option value="en">English</option><option value="uit">Uit</option>
    </select>
    </div></Paneel>
    <div><Paneel titel="Externe spelers">
    <p>Welke spelers je onder "Meer" in de videospeler ziet. Met accounts geldt je keuze op al je apparaten.</p>
    <div className="form-check form-switch mb-3">
      <input id="extern-auto" role="switch" className="form-check-input" type="checkbox" checked={keuze.autoVerberg} onChange={e => zetKeuze({ ...keuze, autoVerberg: e.target.checked })} />
      <label className="form-check-label" htmlFor="extern-auto">Automatisch verbergen wat niet op het apparaat werkt</label>
      <div className="small text-muted">Staat PotPlayer aan en kijk je op een Mac, dan zie je hem daar niet.</div>
    </div>
    {keuzeFout && <p role="alert" className="text-danger">{keuzeFout}</p>}
    <div className="table-responsive"><table className="table table-hover align-middle mb-0">
      <thead><tr><th>Speler</th>{SYSTEMEN.map(([id, naam]) => <th key={id} className={`text-center${id === systeem() ? ' table-active' : ''}`}>{naam}{id === systeem() && <div className="small fw-normal text-muted">dit apparaat</div>}</th>)}<th className="text-center">Tonen</th></tr></thead>
      <tbody>{spelers.map(speler => <tr key={speler.id}>
        <td><label className="fw-bold" htmlFor={`extern-${speler.id}`}>{speler.naam}</label><div className="small text-muted">{speler.uitleg}</div>{speler.aan && !speler.zichtbaar && <div className="small text-warning-emphasis">Op dit apparaat verborgen</div>}</td>
        {SYSTEMEN.map(([id, naam]) => <td key={id} className={`text-center${id === systeem() ? ' table-active' : ''}`}>{speler.voor.includes(id) && <span aria-label={`Werkt op ${naam}`}>✔</span>}</td>)}
        <td><div className="form-check form-switch d-flex justify-content-center mb-0"><input id={`extern-${speler.id}`} role="switch" className="form-check-input" type="checkbox" checked={speler.aan} onChange={e => zetKeuze({ ...keuze, keuzes: { ...keuze.keuzes, [speler.id]: e.target.checked } })} /></div></td>
      </tr>)}</tbody>
    </table></div>
    </Paneel></div>
  </div>
}

function MetadataFormulier({ bron, bijwerken }: { bron: MetadataInstellingen; bijwerken: (waarden: MetadataInstellingen) => void }) {
  const [aan, zetAan] = useState(bron.aan)
  const [taal, zetTaal] = useState(bron.taal)
  const [sleutel, zetSleutel] = useState('')
  const [wissen, zetWissen] = useState(false)
  const [melding, zetMelding] = useState('')
  const [fout, zetFout] = useState('')
  const [veldfouten, zetVeldfouten] = useState<Record<string, string>>({})
  const opslaan = useMutation({
    mutationFn: () => api.metadataInstellingenOpslaan({ aan, taal, ...(wissen ? { sleutel: '' } : sleutel ? { sleutel } : {}) }),
    onSuccess: () => {
      bijwerken({ aan, taal, sleutelIngesteld: wissen ? false : Boolean(sleutel) || bron.sleutelIngesteld })
      zetSleutel(''); zetWissen(false); zetMelding('Opgeslagen'); zetFout(''); zetVeldfouten({})
    },
    onError: error => { if (error instanceof ApiFout && error.fouten) zetVeldfouten(error.fouten); else zetFout(error instanceof Error ? error.message : 'Posters opslaan mislukt.') },
  })
  const testen = useMutation({ mutationFn: api.metadataTesten, onSuccess: r => { zetMelding(r.melding); zetFout('') }, onError: error => { zetFout(error instanceof Error ? error.message : 'TMDB-test mislukt.'); zetMelding('') } })
  return <Paneel titel="Posters en filminfo (TMDB)"><form className={styles.formulier} onSubmit={e => { e.preventDefault(); opslaan.mutate() }}>
    <h3 className="visually-hidden">Posters en filminfo (TMDB)</h3>
    <p>Gebruik je eigen TMDB API-sleutel. <a href="https://www.themoviedb.org/settings/api" target="_blank" rel="noreferrer">TMDB API-instellingen</a></p>
    <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={aan} onChange={e => zetAan(e.target.checked)} /></span> Posters en filminfo ophalen<Tip bij="metadata-aan" /></label>
    <label className="form-label" htmlFor="metadata-taal">Taal<Tip bij="metadata-taal" /></label>
    <select className="form-select" id="metadata-taal" value={taal} onChange={e => zetTaal(e.target.value)}><option value="nl-NL">Nederlands</option><option value="en-US">English</option><option value="de-DE">Deutsch</option><option value="fr-FR">Français</option></select>
    <label className="form-label" htmlFor="metadata-sleutel">TMDB API-sleutel<Tip bij="metadata-sleutel" /></label>
    <div className="input-group"><span className="input-group-text"><Teken naam="key" /></span><input className="form-control" id="metadata-sleutel" type="password" autoComplete="new-password" value={sleutel} placeholder={bron.sleutelIngesteld && !wissen ? 'Sleutel ingesteld; leeg laten om te behouden' : 'Voer je API-sleutel in'} onChange={e => { zetSleutel(e.target.value); zetWissen(false) }} /></div>
    {sleutel.trim() && <p>Een nieuwe sleutel wordt getest nadat je hem hebt opgeslagen.</p>}
    {veldfouten.sleutel && <p role="alert">{veldfouten.sleutel}</p>}
    {bron.sleutelIngesteld && <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => { zetSleutel(''); zetWissen(true); zetMelding('') }}>Sleutel wissen</button>}
    {veldfouten.taal && <p role="alert">{veldfouten.taal}</p>}
    {fout && <p role="alert">{fout}</p>}{melding && <p role="status">{melding}</p>}
    <button className="btn btn-primary" type="submit" disabled={opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
    <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => testen.mutate()} disabled={testen.isPending || !bron.sleutelIngesteld || Boolean(sleutel.trim()) || wissen}>{testen.isPending ? 'Testen…' : 'Testen'}</button>
  </form></Paneel>
}

function ControleFormulier({ bron, bijwerken }: { bron: ControleInstellingen; bijwerken: (waarden: ControleInstellingen) => void }) {
  const [aan, zetAan] = useState(bron.aan)
  const [uur, zetUur] = useState(String(bron.uur))
  const [dagen, zetDagen] = useState(String(bron.dagen))
  const [dagControles, zetDagControles] = useState(String(bron.dagGelijktijdigeControles))
  const [nachtControles, zetNachtControles] = useState(String(bron.nachtGelijktijdigeControles))
  const [fouten, zetFouten] = useState<Record<string, string>>({})
  const [melding, zetMelding] = useState('')
  const opslaan = useMutation({
    mutationFn: api.controleInstellingenOpslaan,
    onSuccess: (_data, waarden) => { bijwerken(waarden); zetUur(String(waarden.uur)); zetDagen(String(waarden.dagen)); zetDagControles(String(waarden.dagGelijktijdigeControles)); zetNachtControles(String(waarden.nachtGelijktijdigeControles)); zetMelding('Opgeslagen'); zetFouten({}) },
    onError: error => { if (error instanceof ApiFout && error.fouten) zetFouten(error.fouten); else zetFouten({ algemeen: error instanceof Error ? error.message : 'Instellingen opslaan mislukt.' }) },
  })
  const submit = (event: FormEvent) => {
    event.preventDefault()
    const nieuweFouten: Record<string, string> = {}
    const uurNummer = Number(uur), dagenNummer = Number(dagen), dagNummer = Number(dagControles), nachtNummer = Number(nachtControles)
    if (!Number.isInteger(uurNummer) || uurNummer < 0 || uurNummer > 23) nieuweFouten.uur = 'Kies een uur van 0 tot 23.'
    if (!Number.isInteger(dagenNummer) || dagenNummer < 1 || dagenNummer > 365) nieuweFouten.dagen = 'Kies een interval van 1 tot 365 dagen.'
    if (!Number.isInteger(dagNummer) || dagNummer < 1 || dagNummer > 16) nieuweFouten.dagGelijktijdigeControles = 'Kies 1 tot 16 controles.'
    if (!Number.isInteger(nachtNummer) || nachtNummer < 1 || nachtNummer > 16) nieuweFouten.nachtGelijktijdigeControles = 'Kies 1 tot 16 controles.'
    zetFouten(nieuweFouten); zetMelding('')
    if (!Object.keys(nieuweFouten).length) opslaan.mutate({ aan, uur: uurNummer, dagen: dagenNummer, dagGelijktijdigeControles: dagNummer, nachtGelijktijdigeControles: nachtNummer })
  }
  return <Paneel titel="Usenet-beschikbaarheid controleren"><form className={styles.formulier} noValidate onSubmit={submit}>
    <h3 className="visually-hidden">Usenet-beschikbaarheid controleren</h3>
    <p>De server controleert een steekproef van 2% (20–200 stukjes); er wordt niets gedownload.</p>
    <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={aan} onChange={e => zetAan(e.target.checked)} /></span> Nachtelijke controle inschakelen<Tip bij="controle-aan" /></label>
    <label className="form-label" htmlFor="controle-uur">Uur (0–23)<Tip bij="controle-uur" /></label>
    <div className="input-group"><input className="form-control" id="controle-uur" type="number" min="0" max="23" step="1" value={uur} aria-invalid={Boolean(fouten.uur)} onChange={e => zetUur(e.target.value)} /><span className="input-group-text">uur</span></div>
    {fouten.uur && <p role="alert">{fouten.uur}</p>}
    <label className="form-label" htmlFor="controle-dagen">Elke hoeveel dagen (1–365)<Tip bij="controle-dagen" /></label>
    <div className="input-group"><input className="form-control" id="controle-dagen" type="number" min="1" max="365" step="1" value={dagen} aria-invalid={Boolean(fouten.dagen)} onChange={e => zetDagen(e.target.value)} /><span className="input-group-text">dagen</span></div>
    {fouten.dagen && <p role="alert">{fouten.dagen}</p>}
    <label className="form-label" htmlFor="controle-dag">Gelijktijdige controles overdag (1–16)</label>
    <input className="form-control" id="controle-dag" type="number" min="1" max="16" step="1" value={dagControles} aria-invalid={Boolean(fouten.dagGelijktijdigeControles)} onChange={e => zetDagControles(e.target.value)} />
    {fouten.dagGelijktijdigeControles && <p role="alert">{fouten.dagGelijktijdigeControles}</p>}
    <label className="form-label" htmlFor="controle-nacht">Gelijktijdige controles 's nachts (01:00–07:00, 1–16)</label>
    <input className="form-control" id="controle-nacht" type="number" min="1" max="16" step="1" value={nachtControles} aria-invalid={Boolean(fouten.nachtGelijktijdigeControles)} onChange={e => zetNachtControles(e.target.value)} />
    {fouten.nachtGelijktijdigeControles && <p role="alert">{fouten.nachtGelijktijdigeControles}</p>}
    {fouten.algemeen && <p role="alert">{fouten.algemeen}</p>}
    {melding && <p role="status">{melding}</p>}
    <button className="btn btn-primary" type="submit" disabled={opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
  </form></Paneel>
}

function BibliotheekFormulier({ bron, bijwerken }: { bron: BibliotheekInstellingen; bijwerken: (waarden: BibliotheekInstellingen) => void }) {
  const [map, zetMap] = useState(bron.map ?? '')
  const [basisUrl, zetBasisUrl] = useState(bron.basisUrl ?? '')
  const [automatisch, zetAutomatisch] = useState(bron.automatisch ?? false)
  const [terugkijkDagen, zetTerugkijkDagen] = useState(String(bron.terugkijkDagen ?? 14))
  const [maxPerRonde, zetMaxPerRonde] = useState(String(bron.maxPerRonde ?? 10))
  const [fouten, zetFouten] = useState<Record<string, string>>({})
  const [melding, zetMelding] = useState('')
  const opslaan = useMutation({
    mutationFn: api.bibliotheekInstellingenOpslaan,
    onSuccess: (_data, waarden) => { bijwerken(waarden); zetMelding('Opgeslagen'); zetFouten({}) },
    onError: error => { if (error instanceof ApiFout && error.fouten) zetFouten(error.fouten); else zetFouten({ algemeen: error instanceof Error ? error.message : 'Bibliotheekinstellingen opslaan mislukt.' }) },
  })
  return <form className={styles.kolommen} noValidate onSubmit={e => { e.preventDefault(); zetMelding(''); opslaan.mutate({ map: map.trim() || null, basisUrl: basisUrl.trim() || null, automatisch, terugkijkDagen: Number(terugkijkDagen), maxPerRonde: Number(maxPerRonde) }) }}>
    <Paneel titel="Streamingbibliotheek"><div className={styles.formulier}>
    <h3 className="visually-hidden">Streamingbibliotheek</h3>
    <p>Voeg deze map in Jellyfin toe als bibliotheek (Films en Series apart). Het serveradres moet bereikbaar zijn vanaf Jellyfin; gebruik dus geen localhost als Jellyfin op een ander apparaat draait.</p>
    <label className="form-label" htmlFor="bibliotheek-map">Map op de server<Tip bij="bibliotheek-map" /></label>
    <ServerMapKiezer id="bibliotheek-map" value={map} onChange={zetMap} />
    {fouten.map && <p role="alert">{fouten.map}</p>}
    <label className="form-label" htmlFor="bibliotheek-url">Serveradres<Tip bij="bibliotheek-url" /></label>
    <div className="input-group"><span className="input-group-text"><Teken naam="globe" /></span><input className="form-control" id="bibliotheek-url" type="url" placeholder="http://192.168.1.10:8100" value={basisUrl} onChange={e => zetBasisUrl(e.target.value)} aria-invalid={Boolean(fouten.basisUrl)} /></div>
    {fouten.basisUrl && <p role="alert">{fouten.basisUrl}</p>}
    </div></Paneel>
    <Paneel titel="Automatisch toevoegen"><div className={styles.formulier}>
    <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={automatisch} onChange={e => zetAutomatisch(e.target.checked)} aria-invalid={Boolean(fouten.automatisch)} /></span> Automatisch toevoegen<Tip bij="bibliotheek-automatisch" /></label>
    {fouten.automatisch && <p role="alert">{fouten.automatisch}</p>}
    {automatisch && <>
      <label className="form-label" htmlFor="bibliotheek-terugkijk">Terugkijkperiode (dagen)<Tip bij="bibliotheek-terugkijk" /></label>
      <div className="input-group"><input className="form-control" id="bibliotheek-terugkijk" type="number" min="1" max="365" step="1" value={terugkijkDagen} onChange={e => zetTerugkijkDagen(e.target.value)} aria-invalid={Boolean(fouten.terugkijkDagen)} /><span className="input-group-text">dagen</span></div>
      {fouten.terugkijkDagen && <p role="alert">{fouten.terugkijkDagen}</p>}
      <label className="form-label" htmlFor="bibliotheek-max-per-ronde">Maximaal per ronde<Tip bij="bibliotheek-max-per-ronde" /></label>
      <input className="form-control" id="bibliotheek-max-per-ronde" type="number" min="1" max="100" step="1" value={maxPerRonde} onChange={e => zetMaxPerRonde(e.target.value)} aria-invalid={Boolean(fouten.maxPerRonde)} />
      {fouten.maxPerRonde && <p role="alert">{fouten.maxPerRonde}</p>}
      <p>Na elke spot-ophaalronde zet de server nieuwe films en afleveringen van de laatste N dagen in de bibliotheek (beste versie volgens Instellingen → Release). Automatisch toegevoegde items gaan er na N dagen weer uit; wat je zelf toevoegt blijft.</p>
    </>}
    {fouten.algemeen && <p role="alert">{fouten.algemeen}</p>}
    {melding && <p role="status">{melding}</p>}
    <button className="btn btn-primary" type="submit" disabled={opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
    </div></Paneel>
  </form>
}

function DownloadMapForm({ bron, bijwerken }: { bron: DownloadMapInstellingen; bijwerken: (waarden: DownloadMapInstellingen) => void }) {
  const [map, zetMap] = useState(bron.map)
  const [melding, zetMelding] = useState('')
  const opslaan = useMutation({
    mutationFn: () => api.downloadMapOpslaan(map.trim()),
    onSuccess: waarden => { bijwerken(waarden); zetMap(waarden.map); zetMelding('Downloadmap opgeslagen.') },
    onError: error => zetMelding(error instanceof Error ? error.message : 'Downloadmap opslaan is mislukt.'),
  })
  const standaard = useMutation({
    mutationFn: api.downloadMapStandaard,
    onSuccess: waarden => { bijwerken(waarden); zetMap(waarden.map); zetMelding('De standaard downloadmap wordt gebruikt.') },
    onError: error => zetMelding(error instanceof Error ? error.message : 'De standaard downloadmap instellen is mislukt.'),
  })
  const bezig = opslaan.isPending || standaard.isPending
  return <form className={styles.kolommen} noValidate onSubmit={event => { event.preventDefault(); zetMelding(''); opslaan.mutate() }}>
    <Paneel titel="Downloadmap"><div className={styles.formulier}>
      <p>Hier bewaart NZBstreamer gedownloade en uitgepakte bestanden. Kies een map op de server, bijvoorbeeld op een externe schijf. De browser bladert door de mappen van de server; NZBstreamer test bij opslaan of de map schrijfbaar is.</p>
      <label className="form-label" htmlFor="download-map">Map op de server</label>
      <ServerMapKiezer id="download-map" value={map} onChange={waarde => { zetMap(waarde); zetMelding('') }} />
      {!bron.eigenMap && <small>Standaardmap: {bron.standaardMap}</small>}
      {melding && <p role={opslaan.isError || standaard.isError ? 'alert' : 'status'}>{melding}</p>}
      <div className="d-flex gap-2">
        <button className="btn btn-primary" type="submit" disabled={bezig || !map.trim()}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
        {bron.eigenMap && <button className="btn btn-outline-secondary" type="button" disabled={bezig} onClick={() => { zetMelding(''); standaard.mutate() }}>{standaard.isPending ? 'Herstellen…' : 'Standaardmap gebruiken'}</button>}
      </div>
    </div></Paneel>
  </form>
}

function ServerUpdatesForm({ bron, bijwerken }: { bron: ServerUpdatesGegevens; bijwerken: (waarden: ServerUpdatesGegevens) => void }) {
  const [automatisch, zetAutomatisch] = useState(bron.automatisch)
  const [status, zetStatus] = useState<ServerUpdateStatus>(bron.status)
  const [melding, zetMelding] = useState('')
  const opslaan = useMutation({
    mutationFn: () => api.serverUpdatesOpslaan({ automatisch }),
    onSuccess: () => { bijwerken({ ...bron, automatisch }); zetMelding('Update-instellingen opgeslagen.') },
    onError: error => zetMelding(error instanceof Error ? error.message : 'Update-instellingen opslaan is mislukt.'),
  })
  const controleren = useMutation({
    mutationFn: api.serverUpdatesControleren,
    onSuccess: waarde => { zetStatus(waarde); zetMelding(waarde.melding ?? '') },
    onError: error => zetMelding(error instanceof Error ? error.message : 'GitHub-release controleren is mislukt.'),
  })
  const updateBeschikbaar = status.fase === 'beschikbaar'
  return <div className={styles.kolommen}>
    <Paneel titel="Server en webclient bijwerken"><div className={styles.formulier}>
      <p>De server levert ook de gekoppelde webclient. Een serverupdate werkt ze daarom samen bij. Automatisch installeren staat standaard uit.</p>
      <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={automatisch} onChange={event => { zetAutomatisch(event.target.checked); zetMelding('') }} /></span> Updates automatisch installeren</label>
      <p>Releases worden rechtstreeks van GitHub opgehaald en op SHA-256 gecontroleerd.</p>
      <div className="d-flex gap-2 mt-3">
        <button className="btn btn-primary" type="button" disabled={opslaan.isPending} onClick={() => { zetMelding(''); opslaan.mutate() }}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
        <button className="btn btn-outline-primary" type="button" disabled={controleren.isPending} onClick={() => { zetMelding(''); controleren.mutate() }}>{controleren.isPending ? 'Controleren…' : 'Nu controleren'}</button>
      </div>
      <p className="mt-3 mb-1">Huidige versie: {status.huidigeVersie}</p>
      {status.nieuwsteVersie && status.nieuwsteVersie !== status.huidigeVersie && <p>Beschikbaar: {status.nieuwsteVersie}{status.releaseUrl && <> — <a href={status.releaseUrl} target="_blank" rel="noreferrer">release bekijken</a></>}</p>}
      {updateBeschikbaar && <p>Bestand: {status.bestand} (SHA-256 gecontroleerd na download)</p>}
      {status.melding && <p role={status.fase === 'fout' ? 'alert' : 'status'}>{status.melding}</p>}
      {melding && <p role={opslaan.isError || controleren.isError ? 'alert' : 'status'}>{melding}</p>}
      {status.gecontroleerd && <small>Laatst gecontroleerd: {new Date(status.gecontroleerd).toLocaleString('nl-NL')}</small>}
    </div></Paneel>
  </div>
}

function SabnzbdFormulier({ bron, bijwerken }: { bron: SabnzbdInstellingen; bijwerken: (waarden: SabnzbdInstellingen) => void }) {
  const [url, zetUrl] = useState(bron.url)
  const [sleutel, zetSleutel] = useState('')
  const [wissen, zetWissen] = useState(false)
  const [aan, zetAan] = useState(bron.aan)
  const [melding, zetMelding] = useState('')
  const [fout, zetFout] = useState('')
  const [veldfouten, zetVeldfouten] = useState<Record<string, string>>({})
  const opslaan = useMutation({
    mutationFn: () => api.sabnzbdInstellingenOpslaan({ url, aan, ...(sleutel.trim() ? { apiSleutel: sleutel.trim() } : {}), ...(wissen ? { sleutelWissen: true } : {}) }),
    onSuccess: waarden => { bijwerken(waarden); zetUrl(waarden.url); zetSleutel(''); zetWissen(false); zetMelding('SABnzbd-instellingen opgeslagen.'); zetFout(''); zetVeldfouten({}) },
    onError: error => { if (error instanceof ApiFout && error.fouten) zetVeldfouten(error.fouten); else zetFout(error instanceof Error ? error.message : 'SABnzbd-instellingen opslaan mislukt.') },
  })
  const testen = useMutation({ mutationFn: api.sabnzbdTest, onSuccess: resultaat => { zetMelding(resultaat.melding); zetFout('') }, onError: error => { zetFout(error instanceof Error ? error.message : 'SABnzbd-test mislukt.'); zetMelding('') } })
  const gewijzigd = aan !== bron.aan || url !== bron.url || Boolean(sleutel.trim()) || wissen
  return <Paneel titel="SABnzbd-verbinding"><form className={styles.formulier} onSubmit={event => { event.preventDefault(); opslaan.mutate() }}>
    <h3 className="visually-hidden">SABnzbd-verbinding</h3>
    <p>NZBstreamer stuurt NZB-bestanden rechtstreeks naar de SABnzbd-wachtrij. De API-sleutel wordt alleen op de server opgeslagen.</p>
    <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={aan} onChange={event => { zetAan(event.target.checked); zetMelding('') }} /></span> SABnzbd gebruiken</label>
    {!aan && <p className={styles.afgeleid}>Uit: de SABnzbd-knoppen zijn verborgen en er wordt niets verstuurd. Adres en sleutel blijven bewaard.</p>}
    <label className="form-label" htmlFor="sabnzbd-url">SABnzbd-adres<Tip bij="sabnzbd-url" /></label>
    <div className="input-group"><span className="input-group-text"><Teken naam="globe" /></span><input className="form-control" id="sabnzbd-url" type="url" inputMode="url" placeholder="http://192.168.1.20:8080" value={url} onChange={event => { zetUrl(event.target.value); zetMelding('') }} aria-invalid={Boolean(veldfouten.url)} /></div>
    {veldfouten.url && <p role="alert">{veldfouten.url}</p>}
    <label className="form-label" htmlFor="sabnzbd-sleutel">API-sleutel<Tip bij="sabnzbd-sleutel" /></label>
    <div className="input-group"><span className="input-group-text"><Teken naam="key" /></span><input className="form-control" id="sabnzbd-sleutel" type="password" autoComplete="new-password" value={sleutel} placeholder={bron.sleutelIngesteld && !wissen ? 'Sleutel ingesteld; leeg laten om te behouden' : 'Voer de SABnzbd API-sleutel in'} onChange={event => { zetSleutel(event.target.value); zetWissen(false); zetMelding('') }} /></div>
    {bron.sleutelIngesteld && <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={wissen} onChange={event => { zetWissen(event.target.checked); zetSleutel(''); zetMelding('') }} /></span> API-sleutel wissen<Tip bij="sabnzbd-wissen" /></label>}
    {fout && <p role="alert">{fout}</p>}{melding && <p role="status">{melding}</p>}
    <div className={styles.acties}>
      <button className="btn btn-primary" type="submit" disabled={!gewijzigd || opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
      <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => testen.mutate()} disabled={gewijzigd || !bron.sleutelIngesteld || testen.isPending}>{testen.isPending ? 'Testen…' : 'Verbinding testen'}</button>
    </div>
    <p className={styles.afgeleid}>{bron.sleutelIngesteld ? 'API-sleutel is ingesteld.' : 'Nog geen API-sleutel ingesteld.'}</p>
  </form></Paneel>
}

function WeergaveInstellingenFormulier() {
  const [waarden, zetWaarden] = useState(leesWeergave)
  const wijzig = (nieuw: SpotWeergaveInstellingen) => { zetWaarden(nieuw); schrijfWeergave(nieuw) }
  const wijzigHoofd = (sleutel: Hoofdcategorie, aan: boolean) => wijzig({ ...waarden, hoofdcategorieen: { ...waarden.hoofdcategorieen, [sleutel]: aan } })
  const wijzigSub = (sleutel: keyof SpotWeergaveInstellingen['subcategorieen'], aan: boolean) => wijzig({ ...waarden, subcategorieen: { ...waarden.subcategorieen, [sleutel]: aan } })
  const wijzigKaart = (sleutel: keyof SpotWeergaveInstellingen['kaartvelden'], aan: boolean) => wijzig({ ...waarden, kaartvelden: { ...waarden.kaartvelden, [sleutel]: aan } })
  const hoofdcategorieen: { sleutel: Hoofdcategorie; label: string }[] = [
    { sleutel: 'beeld', label: 'Beeld' }, { sleutel: 'geluid', label: 'Geluid' },
    { sleutel: 'spellen', label: 'Spellen' }, { sleutel: 'applicaties', label: 'Applicaties' },
  ]
  return <div className={styles.kolommen}>
    <h3 className="visually-hidden">Weergave</h3>
    <Paneel titel="Hoofdcategorieën"><fieldset className={styles.velden}>
      <legend className="visually-hidden">Hoofdcategorieën</legend>
      {hoofdcategorieen.map(c => <label key={c.sleutel}><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={waarden.hoofdcategorieen[c.sleutel]} onChange={e => wijzigHoofd(c.sleutel, e.target.checked)} /></span> {c.label}</label>)}
    </fieldset></Paneel>
    <Paneel titel="Subcategorieën"><fieldset className={styles.velden}>
      <legend className="visually-hidden">Subcategorieën</legend>
      {CATEGORIEEN.filter(c => CATEGORIE_SUBCODE[c.id]).map(c => <label key={c.id}><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={waarden.subcategorieen[c.id as keyof SpotWeergaveInstellingen['subcategorieen']]} onChange={e => wijzigSub(c.id as keyof SpotWeergaveInstellingen['subcategorieen'], e.target.checked)} /></span> {c.naam}</label>)}
    </fieldset></Paneel>
    <Paneel titel="Lijst"><div className={styles.formulier}>
    <div className={styles.veld}>
      <label className="form-label" htmlFor="weergave-indeling">Standaardweergave<Tip bij="weergave-indeling" /></label>
      <select className="form-select" id="weergave-indeling" value={waarden.indeling} onChange={e => wijzig({ ...waarden, indeling: e.target.value as SpotWeergaveInstellingen['indeling'] })}>
        <option value="kaarten">Kaarten</option><option value="lijst">Lijst</option>
      </select>
    </div>
    <div className={styles.veld}>
      <label className="form-label" htmlFor="weergave-per-pagina">Aantal per pagina<Tip bij="weergave-per-pagina" /></label>
      <select className="form-select" id="weergave-per-pagina" value={waarden.perPagina} onChange={e => wijzig({ ...waarden, perPagina: Number(e.target.value) as SpotWeergaveInstellingen['perPagina'] })}>
        {[25, 50, 100, 200].map(aantal => <option key={aantal} value={aantal}>{aantal}</option>)}
      </select>
    </div>
    <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={waarden.gegroepeerd} onChange={e => wijzig({ ...waarden, gegroepeerd: e.target.checked })} /></span> Versies groeperen<Tip bij="weergave-groeperen" /></label>
    <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={waarden.autoLaden} onChange={e => wijzig({ ...waarden, autoLaden: e.target.checked })} /></span> Automatisch bijladen bij scrollen<Tip bij="weergave-autoladen" /></label>
    </div></Paneel>
    <Paneel titel="Detailpagina"><label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" aria-label="Usenet-beschikbaarheid tonen" className="form-check-input" type="checkbox" checked={waarden.toonBeschikbaarheid === true} onChange={e => wijzig({ ...waarden, toonBeschikbaarheid: e.target.checked })} /></span> Usenet-beschikbaarheid tonen (standaard uit)</label></Paneel>
    <Paneel titel="Paneelknoppen"><div className={styles.formulier}>
      <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" aria-label="Paneelknop minimaliseren tonen" className="form-check-input" type="checkbox" checked={waarden.toonPaneelMinimaliseren !== false} onChange={e => wijzig({ ...waarden, toonPaneelMinimaliseren: e.target.checked })} /></span> Minimaliseerknop tonen (standaard aan)</label>
      <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" aria-label="Paneelknop volledig scherm tonen" className="form-check-input" type="checkbox" checked={waarden.toonPaneelVolledigScherm === true} onChange={e => wijzig({ ...waarden, toonPaneelVolledigScherm: e.target.checked })} /></span> Volledig-schermknop tonen (standaard uit)</label>
    </div></Paneel>
    <Paneel titel="Op kaarten tonen"><fieldset className={styles.velden}>
      <legend className="visually-hidden">Op kaarten tonen</legend>
      {([["imdb", "IMDb-cijfer"], ["reacties", "Reacties"], ["grootte", "Grootte"], ["afzender", "Afzender"], ["datum", "Datum"], ["ster", "Ster (bewaren)"], ["nzb", "NZB-knop"], ["ddl", "DDL-knop (direct downloaden)"], ["speel", "Speel-knop (afspelen in de browser)"], ["sab", "SAB-knop (SABnzbd)"]] as const).map(([sleutel, label]) =>
        <label key={sleutel}><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={waarden.kaartvelden[sleutel]} onChange={e => wijzigKaart(sleutel, e.target.checked)} /></span> {label}</label>)}
      <KaartPluginKnoppen verborgen={waarden.verborgenKnoppen ?? []} wijzig={verborgenKnoppen => wijzig({ ...waarden, verborgenKnoppen })} />
    </fieldset></Paneel>
    <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => wijzig({ ...STANDAARD_WEERGAVE, hoofdcategorieen: { ...STANDAARD_WEERGAVE.hoofdcategorieen }, subcategorieen: { ...STANDAARD_WEERGAVE.subcategorieen }, kaartvelden: { ...STANDAARD_WEERGAVE.kaartvelden }, verborgenKnoppen: [] })}>Standaard herstellen</button>
    <p>Wijzigingen worden op dit apparaat meteen bewaard.</p>
  </div>
}

const wachtwoordRijSleutel = (r: import('../../../api/typen').BekendWachtwoord) => JSON.stringify([r.wachtwoord, r.afzender, r.categorie])

function WachtwoordenPaneel() {
  const cache = useQueryClient()
  const lijst = useQuery({ queryKey: ['wachtwoorden'], queryFn: api.wachtwoorden, retry: false })
  const instellingen = useQuery({ queryKey: ['instellingen', 'wachtwoorden'], queryFn: api.wachtwoordInstellingen, retry: false })
  const [nieuw, zetNieuw] = useState('')
  const [zichtbaar, zetZichtbaar] = useState<Set<string>>(() => new Set())
  const toevoegen = useMutation({
    mutationFn: api.wachtwoordToevoegen,
    onSuccess: async () => { zetNieuw(''); await cache.invalidateQueries({ queryKey: ['wachtwoorden'] }) },
  })
  const verwijderen = useMutation({
    mutationFn: ({ wachtwoord, afzender }: { wachtwoord: string; afzender: string | null }) => api.wachtwoordVerwijderen(wachtwoord, afzender),
    onSuccess: () => cache.invalidateQueries({ queryKey: ['wachtwoorden'] }),
  })
  if (lijst.isPending || instellingen.isPending) return <p role="status">Wachtwoorden laden…</p>
  if (lijst.isError || instellingen.isError) return <div role="alert"><p>De wachtwoorden konden niet worden geladen.</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => { void lijst.refetch(); void instellingen.refetch() }}>Opnieuw proberen</button></div>

  return <div className={styles.kolommen}>
    <WachtwoordVoorkeurForm bron={instellingen.data} bijwerken={waarden => cache.setQueryData(['instellingen', 'wachtwoorden'], waarden)} />
    <Paneel titel="Wachtwoord toevoegen"><form className={styles.wachtwoordToevoegen} onSubmit={e => { e.preventDefault(); if (nieuw.trim()) toevoegen.mutate(nieuw) }}>
      <label className="form-label" htmlFor="eigen-wachtwoord">Eigen wachtwoord toevoegen<Tip bij="eigen-wachtwoord" /></label>
      <div className="input-group"><span className="input-group-text"><Teken naam="lock" /></span><input className="form-control" id="eigen-wachtwoord" type="password" autoComplete="new-password" maxLength={128} value={nieuw} onChange={e => zetNieuw(e.target.value)} /></div>
      <button className="btn btn-primary" type="submit" disabled={!nieuw.trim() || toevoegen.isPending}>{toevoegen.isPending ? 'Toevoegen…' : 'Toevoegen'}</button>
      {toevoegen.isError && <p role="alert">{toevoegen.error.message || 'Wachtwoord toevoegen mislukt.'}</p>}
    </form></Paneel>
    {verwijderen.isError && <p role="alert">{verwijderen.error.message || 'Wachtwoord verwijderen mislukt.'}</p>}
    {lijst.data.length === 0 ? <p>Nog geen wachtwoorden. Werkt een wachtwoord bij afspelen, dan komt het hier.</p> : <div className={styles.wachtwoordTabel}>
      <table className="table table-striped table-hover align-middle">
        <thead><tr><th>Wachtwoord</th><th>Afzender</th><th>Keren gewerkt</th><th>Laatst</th><th>Type</th><th>Actie</th></tr></thead>
        <tbody>{lijst.data.map(r => {
          const sleutel = wachtwoordRijSleutel(r)
          const toon = zichtbaar.has(sleutel)
          return <tr key={sleutel}>
            <td><code>{toon ? r.wachtwoord : '••••••'}</code> <button className="btn btn-sm btn-outline-primary" type="button" aria-label={toon ? 'Wachtwoord verbergen' : 'Wachtwoord tonen'} onClick={() => zetZichtbaar(huidig => { const nieuwSet = new Set(huidig); if (toon) nieuwSet.delete(sleutel); else nieuwSet.add(sleutel); return nieuwSet })}>{toon ? '🙈' : '👁'}</button></td>
            <td>{r.afzender || 'iedereen'}</td><td>{r.keren}</td><td>{new Date(r.laatst).toLocaleDateString('nl-NL')}</td><td>{r.eigen ? 'eigen' : ''}</td>
            <td><button className="btn btn-sm btn-outline-danger" type="button" onClick={() => verwijderen.mutate({ wachtwoord: r.wachtwoord, afzender: r.afzender })} disabled={verwijderen.isPending}>Verwijderen</button></td>
          </tr>
        })}</tbody>
      </table>
    </div>}
  </div>
}

function WachtwoordVoorkeurForm({ bron, bijwerken }: { bron: WachtwoordInstellingen; bijwerken: (waarden: WachtwoordInstellingen) => void }) {
  const [waarden, zetWaarden] = useState(bron)
  const [melding, zetMelding] = useState('')
  const [fout, zetFout] = useState('')
  const [veldfouten, zetVeldfouten] = useState<Record<string, string>>({})
  const opslaan = useMutation({
    mutationFn: api.wachtwoordInstellingenOpslaan,
    onSuccess: (_data, opgeslagen) => { bijwerken(opgeslagen); zetWaarden(opgeslagen); zetMelding('Opgeslagen'); zetFout(''); zetVeldfouten({}) },
    onError: error => {
      if (error instanceof ApiFout && error.fouten) zetVeldfouten(error.fouten)
      else zetFout(error instanceof Error ? error.message : 'Opslaan mislukt.')
    },
  })
  const gewijzigd = JSON.stringify(waarden) !== JSON.stringify(bron)
  const wijzig = (patch: Partial<WachtwoordInstellingen>) => { zetWaarden(v => ({ ...v, ...patch })); zetMelding(''); zetFout(''); zetVeldfouten({}) }
  return <Paneel titel="Automatisch proberen"><form className={styles.wachtwoordVoorkeur} onSubmit={e => { e.preventDefault(); if (gewijzigd) opslaan.mutate(waarden) }}>
    <h3 className="visually-hidden">Automatisch proberen</h3>
    <fieldset disabled={opslaan.isPending} className={styles.wachtwoordVoorkeurVelden}>
      <label><span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" type="checkbox" checked={waarden.aan} onChange={e => wijzig({ aan: e.target.checked })} /></span> Wachtwoorden onthouden en automatisch proberen<Tip bij="wachtwoorden-aan" /></label>
      <label className="form-label" htmlFor="max-kandidaten">Maximaal proberen<Tip bij="max-kandidaten" /></label>
      <input className="form-control" id="max-kandidaten" type="number" min="1" max="50" step="1" value={waarden.maxKandidaten} aria-invalid={Boolean(veldfouten.maxKandidaten)} onChange={e => wijzig({ maxKandidaten: e.target.value === '' ? 1 : Number(e.target.value) })} />
      {veldfouten.maxKandidaten && <span className={styles.fout}>{veldfouten.maxKandidaten}</span>}
    </fieldset>
    {fout && <p role="alert">{fout}</p>}{melding && <p role="status">{melding}</p>}
    <button className="btn btn-primary" type="submit" disabled={!gewijzigd || opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
  </form></Paneel>
}

function ReleasekeuzeFormulier({ bron, bijwerken }: { bron: ReleaseVoorkeur; bijwerken: (waarden: ReleaseVoorkeur) => void }) {
  const [waarden, zetWaarden] = useState(bron)
  const [bezig, zetBezig] = useState(false)
  const [melding, zetMelding] = useState('')
  const [fout, zetFout] = useState('')
  const [veldfouten, zetVeldfouten] = useState<Record<string, string>>({})
  const gewijzigd = JSON.stringify(waarden) !== JSON.stringify(bron)
  async function opslaan(event: FormEvent) {
    event.preventDefault()
    if (!gewijzigd || bezig) return
    zetBezig(true)
    zetMelding('')
    zetFout('')
    zetVeldfouten({})
    try {
      await api.releaseVoorkeurOpslaan(waarden)
      bijwerken(waarden)
      zetMelding('Opgeslagen')
    } catch (e) {
      if (e instanceof ApiFout && e.fouten) zetVeldfouten(e.fouten)
      else zetFout(e instanceof Error ? e.message : 'Opslaan is mislukt.')
    } finally { zetBezig(false) }
  }
  function wijzig<K extends keyof ReleaseVoorkeur>(veld: K, waarde: ReleaseVoorkeur[K]) {
    zetWaarden(v => ({ ...v, [veld]: waarde }))
    zetVeldfouten(v => ({ ...v, [veld]: '' }))
    zetMelding('')
    zetFout('')
  }
  return <form noValidate onSubmit={opslaan}>
    <Paneel titel="Releasekeuze"><fieldset disabled={bezig} className={styles.velden}>
      <legend className="visually-hidden">Releasekeuze</legend>
      <div className={styles.veld}>
        <label className="form-label" htmlFor="release-resolutie">Maximale resolutie<Tip bij="release-resolutie" /></label>
        <select className="form-select" id="release-resolutie" value={waarden.maxResolutie} aria-invalid={Boolean(veldfouten.maxResolutie)} onChange={e => wijzig('maxResolutie', Number(e.target.value) as ReleaseVoorkeur['maxResolutie'])}>
          {[480, 576, 720, 1080, 2160].map(n => <option key={n} value={n}>{n}p</option>)}
        </select>
        {veldfouten.maxResolutie && <span className={styles.fout}>{veldfouten.maxResolutie}</span>}
      </div>
      <div className={styles.veld}>
        <label className="form-label" htmlFor="release-codec">Codec<Tip bij="release-codec" /></label>
        <select className="form-select" id="release-codec" value={waarden.codec ?? 'geen'} aria-invalid={Boolean(veldfouten.codec)} onChange={e => wijzig('codec', e.target.value === 'geen' ? null : e.target.value as Exclude<ReleaseVoorkeur['codec'], null>)}>
          <option value="geen">Geen voorkeur</option><option value="H.264">H.264</option><option value="H.265">H.265</option><option value="AV1">AV1</option>
        </select>
        {veldfouten.codec && <span className={styles.fout}>{veldfouten.codec}</span>}
      </div>
      <div className={styles.veld}>
        <label className="form-label" htmlFor="release-grootte">Maximale grootte (GB)<Tip bij="release-grootte" /></label>
        <div className="input-group"><input className="form-control" id="release-grootte" type="number" min="1" max="1000" step="1" value={waarden.maxGrootteGb ?? ''} aria-invalid={Boolean(veldfouten.maxGrootteGb)} onChange={e => wijzig('maxGrootteGb', e.target.value === '' ? null : Number(e.target.value))} /><span className="input-group-text">GB</span></div>
        <small>Leeg = geen grens</small>
        {veldfouten.maxGrootteGb && <span className={styles.fout}>{veldfouten.maxGrootteGb}</span>}
      </div>
      <div className={styles.acties}><button className="btn btn-primary" type="submit" disabled={!gewijzigd || bezig}>{bezig ? 'Opslaan…' : 'Opslaan'}</button></div>
    </fieldset></Paneel>
    {melding && <p role="status">{melding}</p>}
    {fout && <p role="alert" className={styles.fout}>{fout}</p>}
  </form>
}

function GeblokkeerdPaneel({ blokkades }: { blokkades: import('../../../api/typen').Blokkade[] }) {
  const cache = useQueryClient()
  const deblokkeren = useMutation({
    mutationFn: api.spotterDeblokkeer,
    onSuccess: () => cache.invalidateQueries({ queryKey: ['instellingen', 'geblokkeerd'] }),
  })
  return <div className={styles.kolommen}>
    <CentraleBlacklist />
    {blokkades.length === 0 ? <p>Je hebt niemand geblokkeerd.</p> : <div className={styles.blokkades}>
      <h3>Geblokkeerde spotters</h3>
      {deblokkeren.isError && <p role="alert">{deblokkeren.error.message || 'Blokkade opheffen mislukt.'}</p>}
      <table className="table table-striped table-hover align-middle">
        <thead><tr><th>Afzender</th><th>Spotter-id</th><th>Reden</th><th>Sinds</th><th>Actie</th></tr></thead>
        <tbody>{blokkades.map(b => <tr key={b.spotterId}>
          <td>{b.poster || 'Onbekend'}</td><td>{b.spotterId}</td><td>{b.reden || '—'}</td><td>{new Date(b.sinds).toLocaleDateString('nl-NL')}</td>
          <td><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => deblokkeren.mutate(b.spotterId)} disabled={deblokkeren.isPending}>Opheffen</button></td>
        </tr>)}</tbody>
      </table>
    </div>}
  </div>
}

function CentraleBlacklist() {
  const query = useQuery({ queryKey: ['instellingen', 'blacklist'], queryFn: api.blacklist, retry: false, refetchOnWindowFocus: false })
  return <Paneel titel="Centrale blacklist"><section aria-labelledby="centrale-blacklist-kop">
    <h3 id="centrale-blacklist-kop" className="visually-hidden">Centrale blacklist</h3>
    {query.isPending && <p role="status">Blacklistinstellingen laden…</p>}
    {query.isError && <div role="alert"><p>{query.error.message || 'De blacklistinstellingen konden niet worden geladen.'}</p><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void query.refetch()}>Opnieuw proberen</button></div>}
    {query.data && <CentraleBlacklistForm bron={query.data} />}
  </section></Paneel>
}

function CentraleBlacklistForm({ bron }: { bron: Blacklist }) {
  const cache = useQueryClient()
  const [url, zetUrl] = useState(bron.url)
  const [melding, zetMelding] = useState('')
  const [veldFout, zetVeldFout] = useState('')
  const opslaan = useMutation({
    mutationFn: () => api.blacklistOpslaan(url.trim()),
    onSuccess: data => { cache.setQueryData(['instellingen', 'blacklist'], data); zetUrl(data.url); zetVeldFout(''); zetMelding('Adres opgeslagen.') },
    onError: error => { zetMelding(error.message || 'Het adres kon niet worden opgeslagen.'); zetVeldFout(error instanceof ApiFout ? error.fouten?.url ?? '' : '') },
  })
  const bijwerken = useMutation({
    mutationFn: api.blacklistBijwerken,
    onSuccess: data => { cache.setQueryData(['instellingen', 'blacklist'], data); zetUrl(data.url); zetVeldFout(''); zetMelding('Blacklist bijgewerkt.') },
    onError: error => { zetMelding(error.message || 'De blacklist kon niet worden bijgewerkt.') },
  })
  return <>
    <form onSubmit={event => { event.preventDefault(); zetMelding(''); opslaan.mutate() }}>
      <label className="form-label" htmlFor="centrale-blacklist-url">Adres van de centrale blacklist<Tip bij="centrale-blacklist-url" /></label>
      <div className="input-group"><span className="input-group-text"><Teken naam="link" /></span><input className="form-control" id="centrale-blacklist-url" type="text" inputMode="url" value={url} onChange={event => { zetUrl(event.target.value); zetVeldFout(''); zetMelding(''); opslaan.reset() }} aria-invalid={Boolean(veldFout)} aria-describedby={veldFout ? 'centrale-blacklist-fout' : undefined} placeholder="https://…" /></div>
      {veldFout && <p id="centrale-blacklist-fout" role="alert">{veldFout}</p>}
      <button className="btn btn-primary" type="submit" disabled={opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
      <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => { zetMelding(''); bijwerken.mutate() }} disabled={!bron.url || bijwerken.isPending}>{bijwerken.isPending ? 'Bijwerken…' : 'Nu bijwerken'}</button>
    </form>
    <p>{bron.aantal} afzenders{bron.bijgewerkt ? `, bijgewerkt op ${new Date(bron.bijgewerkt).toLocaleString('nl-NL')}` : ', nog niet bijgewerkt'}.</p>
    {melding && <p role={opslaan.isError || bijwerken.isError ? 'alert' : 'status'}>{melding}</p>}
  </>
}

const periodes = [
  { dagen: 7, label: '1 week' }, { dagen: 30, label: '1 maand' }, { dagen: 90, label: '3 maanden' },
  { dagen: 180, label: '6 maanden' }, { dagen: 365, label: '1 jaar' }, { dagen: 730, label: '2 jaar' }, { dagen: 1825, label: '5 jaar' },
]

function AchtergrondFormulier({ bron, bijwerken }: { bron: AchtergrondInstellingen; bijwerken: (waarden: AchtergrondInstellingen) => void }) {
  const [waarden, zetWaarden] = useState(bron)
  const [bezig, zetBezig] = useState(false)
  const [melding, zetMelding] = useState('')
  const [fout, zetFout] = useState('')
  const gewijzigd = JSON.stringify(waarden) !== JSON.stringify(bron)
  const periodeWaarde = waarden.periodeDagen === null ? 'alles' : String(waarden.periodeDagen)
  const afwijkendePeriode = waarden.periodeDagen !== null && !periodes.some(p => p.dagen === waarden.periodeDagen)

  function wijzig<K extends keyof AchtergrondInstellingen>(naam: K, waarde: AchtergrondInstellingen[K]) {
    zetWaarden(huidig => ({ ...huidig, [naam]: waarde }))
    zetMelding('')
    zetFout('')
  }

  async function opslaan(event: FormEvent) {
    event.preventDefault()
    if (!gewijzigd || bezig) return
    if (!Number.isInteger(waarden.syncMinuten) || waarden.syncMinuten < 0 || waarden.syncMinuten > 1440) {
      zetFout('Vul een geheel getal van 0 tot en met 1440 in.')
      return
    }
    zetBezig(true)
    zetMelding('')
    zetFout('')
    try {
      const opgeslagen = await api.achtergrondInstellingenOpslaan(waarden)
      zetWaarden(opgeslagen)
      bijwerken(opgeslagen)
      zetMelding('Opgeslagen')
    } catch (e) {
      zetFout(e instanceof Error ? e.message : 'Opslaan is mislukt.')
    } finally { zetBezig(false) }
  }

  return <form noValidate onSubmit={opslaan}>
    <Paneel titel="Achtergrond"><fieldset disabled={bezig} className={styles.velden}>
      <legend className="visually-hidden">Achtergrond</legend>
      <div className={styles.veld}>
        <label className="form-label" htmlFor="achtergrond-periode">Periode<Tip bij="achtergrond-periode" /></label>
        <select className="form-select" id="achtergrond-periode" value={periodeWaarde} onChange={e => wijzig('periodeDagen', e.target.value === 'alles' ? null : Number(e.target.value))}>
          {afwijkendePeriode && <option value={periodeWaarde}>{waarden.periodeDagen} dagen</option>}
          {periodes.map(p => <option key={p.dagen} value={p.dagen}>{p.label}</option>)}
          <option value="alles">Alles</option>
        </select>
        <small>Geldt voor de eerste synchronisatie; een langere periode haalt geen oudere spots alsnog op.</small>
      </div>
      {([
        ['afbeeldingen', 'Afbeeldingen'], ['beschrijvingen', 'Beschrijvingen'], ['reacties', 'Reacties'],
      ] as const).map(([naam, label]) => <div className={styles.veld} key={naam}>
        <label className="form-label" htmlFor={`achtergrond-${naam}`}>{label}<Tip bij={`achtergrond-${naam}`} /></label>
        <span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" id={`achtergrond-${naam}`} type="checkbox" checked={waarden[naam]} onChange={e => wijzig(naam, e.target.checked)} /></span>
        <small>Vooraf laden kost schijfruimte en verbindingen.</small>
      </div>)}
      <div className={styles.veld}>
        <label className="form-label" htmlFor="achtergrond-sync">Synchroniseren elke (minuten)<Tip bij="achtergrond-sync" /></label>
        <div className="input-group"><input className="form-control" id="achtergrond-sync" type="number" min={0} max={1440} step={1} value={waarden.syncMinuten} onChange={e => wijzig('syncMinuten', e.target.value === '' ? 0 : Number(e.target.value))} /><span className="input-group-text">min</span></div>
        <small>0 = alleen handmatig</small>
      </div>
      <div className={styles.acties}><button className="btn btn-primary" type="submit" disabled={!gewijzigd || bezig}>{bezig ? 'Opslaan…' : 'Opslaan'}</button></div>
    </fieldset></Paneel>
    {melding && <p role="status">{melding}</p>}
    {fout && <p role="alert" className={styles.fout}>{fout}</p>}
  </form>
}

function Veld({ naam, label, fout, kinderen }: { naam: string; label: string; fout?: string; kinderen: ReactNode }) {
  return (
    <div className={styles.veld}>
      <label className="form-label" htmlFor={naam}>{label}<Tip bij={naam} /></label>
      {kinderen}
      {fout && <span id={`${naam}-fout`} className={styles.fout}>{fout}</span>}
    </div>
  )
}

function Formulier({ bron, bijwerken }: { bron: Verbindingen; bijwerken: (waarden: Verbindingen) => void }) {
  const [waarden, zetWaarden] = useState(() => beginwaarden(bron))
  const [wijzigWachtwoord, zetWijzigWachtwoord] = useState(false)
  const [bezig, zetBezig] = useState<'test' | 'opslaan' | null>(null)
  const [fouten, zetFouten] = useState<Record<string, string>>({})
  const [melding, zetMelding] = useState('')
  const [actieFout, zetActieFout] = useState('')
  const [test, zetTest] = useState<VerbindingsTest | null>(null)
  const [recenteNzbs] = useState(leesRecenteNzbs)

  function wijzig<K extends keyof typeof waarden>(naam: K, waarde: typeof waarden[K]) {
    zetWaarden(huidig => ({ ...huidig, [naam]: waarde }))
    zetFouten(huidig => ({ ...huidig, [naam]: '' }))
    zetMelding('')
    zetActieFout('')
    zetTest(null)
  }

  function foutProps(naam: string) {
    return fouten[naam] ? { 'aria-invalid': true, 'aria-describedby': `${naam}-fout` } : {}
  }

  async function uitvoeren(actie: 'test' | 'opslaan') {
    if (bezig) return
    const invoer: VerbindingenWijziging = {
      ...waarden,
      host: waarden.host.trim(),
      poort: Number(waarden.poort),
      gebruiker: waarden.gebruiker.trim() || null,
      maxVerbindingen: Number(waarden.maxVerbindingen),
      syncVerbindingen: Number(waarden.syncVerbindingen),
      retentieJaren: waarden.retentieJaren === '' ? null : Number(waarden.retentieJaren),
      bijnaam: waarden.bijnaam.trim() || 'Anoniem',
    }
    const ongeldigeGetallen = Object.fromEntries(getalvelden
      .filter(({ naam }) => invoer[naam] !== null && !Number.isSafeInteger(invoer[naam]))
      .map(({ naam }) => [naam, 'Vul een geheel getal in.']))
    if (Object.keys(ongeldigeGetallen).length > 0) {
      zetFouten(ongeldigeGetallen)
      zetActieFout('Controleer de gemarkeerde velden.')
      return
    }

    zetBezig(actie)
    zetFouten({})
    zetMelding('')
    zetActieFout('')
    zetTest(null)

    try {
      if (actie === 'test') {
        zetTest(await verbindingenApi.test(invoer))
        return
      }

      await verbindingenApi.opslaan(invoer)
      // Laat het ingevoerde geheim meteen los zodra de server het heeft verwerkt.
      zetWaarden(huidig => ({ ...huidig, wachtwoord: null }))
      zetWijzigWachtwoord(false)
      zetMelding('Opgeslagen')
      try {
        const vernieuwd = await verbindingenApi.lees()
        bijwerken(vernieuwd)
        zetWaarden(beginwaarden(vernieuwd))
      } catch {
        bijwerken({
          ...bron,
          wachtwoordIngesteld: invoer.wachtwoord === null ? bron.wachtwoordIngesteld : invoer.wachtwoord !== '',
        })
        zetActieFout('De opgeslagen instellingen konden niet opnieuw worden geladen.')
      }
    } catch (fout) {
      if (fout instanceof VeldenFout) {
        zetFouten(fout.fouten)
        zetActieFout(fout.message)
      } else {
        zetActieFout(actie === 'test' ? 'De verbindingstest kon niet worden uitgevoerd.' : 'Opslaan is mislukt.')
      }
    } finally {
      zetBezig(null)
    }
  }

  function toonGetal(veld: typeof getalvelden[number]) {
    return (
      <Veld key={veld.naam} naam={veld.naam} label={veld.label} fout={fouten[veld.naam]} kinderen={
        <input className="form-control" id={veld.naam} type="number" min={veld.min} max={'max' in veld ? veld.max : undefined}
          step={1}
          placeholder={veld.naam === 'retentieJaren' ? 'Onbekend' : undefined}
          value={waarden[veld.naam]} onChange={event => wijzig(veld.naam, event.target.value)} {...foutProps(veld.naam)} />
      } />
    )
  }

  const afgeleid = Number(waarden.maxVerbindingen) - Number(waarden.syncVerbindingen)
  const toonIngesteld = bron.wachtwoordIngesteld && !wijzigWachtwoord
  function gebruikVerbindingen(aantal: number) { wijzig('maxVerbindingen', String(aantal)) }
  return (
    <form className={styles.kolommen} noValidate onSubmit={event => { event.preventDefault(); void uitvoeren('opslaan') }}>
      <Paneel titel="Newsserver"><fieldset disabled={bezig !== null} className={styles.velden}>
        <legend className="visually-hidden">Newsserver</legend>
        <Veld naam="bijnaam" label="Bijnaam" fout={fouten.bijnaam} kinderen={
          <div className="input-group"><span className="input-group-text"><Teken naam="smile" /></span><input className="form-control" id="bijnaam" maxLength={64} value={waarden.bijnaam} onChange={event => wijzig('bijnaam', event.target.value)} {...foutProps('bijnaam')} /></div>
        } />
        <Veld naam="provider" label="Provider (optioneel)" kinderen={
          <select className="form-select" id="provider" value={nntpPresets.findIndex(p => p.host === waarden.host.trim() && String(p.poort) === waarden.poort)} onChange={event => {
            const preset = nntpPresets[Number(event.target.value)]
            if (preset) { wijzig('host', preset.host); wijzig('poort', String(preset.poort)); wijzig('ssl', true) }
          }}>
            <option value="-1">Kies provider of vul handmatig in</option>
            {nntpPresets.map((preset, index) => <option key={`${preset.host}:${preset.poort}:${index}`} value={index}>{preset.naam} — {preset.host}:{preset.poort}</option>)}
          </select>
        } />
        <Veld naam="host" label="Host" fout={fouten.host} kinderen={
          <div className="input-group"><span className="input-group-text"><Teken naam="server" /></span><input className="form-control" id="host" value={waarden.host} onChange={event => wijzig('host', event.target.value)} {...foutProps('host')} /></div>
        } />
        {toonGetal(getalvelden[0])}
        <Veld naam="ssl" label="SSL" fout={fouten.ssl} kinderen={
          <span className="form-check form-switch d-inline-block mb-0 me-2 align-middle"><input role="switch" className="form-check-input" id="ssl" type="checkbox" checked={waarden.ssl} onChange={event => wijzig('ssl', event.target.checked)} {...foutProps('ssl')} /></span>
        } />
        {!waarden.ssl && <p className={styles.waarschuwing}>Alleen voor tests op deze computer</p>}
        </fieldset></Paneel>
      <Paneel titel="Account"><fieldset disabled={bezig !== null} className={styles.velden}>
        <legend className="visually-hidden">Account</legend>
        <Veld naam="gebruiker" label="Gebruikersnaam" fout={fouten.gebruiker} kinderen={
          <div className="input-group"><span className="input-group-text"><Teken naam="user" /></span><input className="form-control" id="gebruiker" autoComplete="off" value={waarden.gebruiker} onChange={event => wijzig('gebruiker', event.target.value)} {...foutProps('gebruiker')} /></div>
        } />
        <Veld naam="wachtwoord" label="Wachtwoord" fout={fouten.wachtwoord} kinderen={
          <div className={styles.wachtwoord}>
            {toonIngesteld
              ? <span id="wachtwoord">•••••• (ingesteld)</span>
              : <div className="input-group"><span className="input-group-text"><Teken naam="lock" /></span><input className="form-control" id="wachtwoord" type="password" autoComplete="new-password" value={waarden.wachtwoord ?? ''}
                  onChange={event => wijzig('wachtwoord', event.target.value === '' ? null : event.target.value)} {...foutProps('wachtwoord')} /></div>}
            {toonIngesteld && <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => zetWijzigWachtwoord(true)}>Wijzigen</button>}
            {(bron.wachtwoordIngesteld || waarden.wachtwoord) &&
              <button className="btn btn-sm btn-outline-danger" type="button" onClick={() => { zetWijzigWachtwoord(true); wijzig('wachtwoord', '') }}>Wissen</button>}
          </div>
        } />
        {waarden.wachtwoord === '' && <p>Het wachtwoord wordt gewist bij opslaan.</p>}
        </fieldset></Paneel>
      <Paneel titel="Verbindingen"><fieldset disabled={bezig !== null} className={styles.velden}>
        <legend className="visually-hidden">Verbindingen</legend>
        {getalvelden.slice(1).map(toonGetal)}
        <output className={styles.afgeleid}>Streamen/downloaden: {afgeleid} verbindingen</output>
        <div className={styles.acties}>
          <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => void uitvoeren('test')}>{bezig === 'test' ? 'Verbinding testen…' : 'Test verbinding'}</button>
          <button className="btn btn-primary" type="submit">{bezig === 'opslaan' ? 'Opslaan…' : 'Opslaan'}</button>
        </div>
      </fieldset></Paneel>
      <Snelheidstest recenteNzbs={recenteNzbs} maximum={bron.maxVerbindingen} gebruik={gebruikVerbindingen} />
      {melding && <p role="status">{melding}</p>}
      {actieFout && <p role="alert" className={styles.fout}>{actieFout}</p>}
      {test && (test.ok
        ? <p role="status">{test.melding} ({test.ms} ms)</p>
        : <p role="alert" className={styles.fout}>{test.melding}{test.code !== null && ` (code ${test.code})`}</p>)}
    </form>
  )
}

function aantalStappen(maximum: number) {
  let stappen = 1
  for (let n = 1; n < maximum && stappen < 8; n *= 2) stappen++
  return stappen
}

function Snelheidstest({ recenteNzbs, maximum, gebruik }: { recenteNzbs: RecenteNzb[]; maximum: number; gebruik: (aantal: number) => void }) {
  const [nzbId, zetNzbId] = useState(recenteNzbs[0]?.id ?? '')
  const meting = useMutation({ mutationFn: verbindingenApi.snelheidstest })
  const gelukte = (meting.data ?? []).filter(r => !r.fout && Number.isFinite(r.mBps) && r.mBps >= 0)
  const snelste = gelukte.reduce<SnelheidMeting | null>((beste, rij) => !beste || rij.mBps > beste.mBps ? rij : beste, null)
  const advies = snelste ? [...gelukte].sort((a, b) => a.verbindingen - b.verbindingen).find(r => r.mBps >= snelste.mBps * 0.95) : null
  const balkMaximum = Math.max(0, ...gelukte.map(r => r.mBps))

  return (
    <Paneel titel="Snelheidstest"><section className={styles.snelheid} aria-labelledby="snelheidstitel">
      <h3 id="snelheidstitel" className="visually-hidden">Snelheidstest</h3>
      <p>Gebruikt een NZB om echte stukken op te halen.</p>
      {recenteNzbs.length > 0 ? <>
        <label className="form-label" htmlFor="snelheid-nzb">NZB<Tip bij="snelheid-nzb" /></label>
        <select className="form-select" id="snelheid-nzb" value={nzbId} onChange={e => { zetNzbId(e.target.value); meting.reset() }}>
          {recenteNzbs.map(n => <option key={n.id} value={n.id}>{n.naam}</option>)}
        </select>
        <button className="btn btn-sm btn-outline-primary" type="button" onClick={() => meting.mutate(nzbId)} disabled={!nzbId || meting.isPending}>
          {meting.isPending ? `Bezig… (± ${aantalStappen(maximum)} × 5 s)` : 'Meten'}
        </button>
      </> : <p>Open eerst een NZB met de knop bovenaan.</p>}
      {meting.isError && <p role="alert" className={styles.fout}>{meting.error.message}</p>}
      {meting.data && <>
        <table className={`table table-striped table-hover align-middle ${styles.metingen}`}>
          <thead><tr><th>Verbindingen</th><th>MB/s</th><th>Segmenten</th><th>Resultaat</th><th>Instellen</th></tr></thead>
          <tbody>{meting.data.map(r => <tr key={r.verbindingen} className={r === snelste ? styles.snelste : undefined}>
            <td>{r.verbindingen}</td>
            <td>{r.fout ? '—' : r.mBps.toFixed(2)}{!r.fout && <div className={styles.balk}><span style={{ width: `${balkMaximum ? Math.max(2, r.mBps / balkMaximum * 100) : 0}%` }} /></div>}</td>
            <td>{r.segmenten}</td>
            <td>{r.fout || (r === snelste ? 'Snelste' : '')}</td>
            <td><button className="btn btn-sm btn-outline-primary" type="button" onClick={() => gebruik(r.verbindingen)} disabled={Boolean(r.fout)}>Gebruik {r.verbindingen}</button></td>
          </tr>)}</tbody>
        </table>
        {advies && <p role="status">Advies: {advies.verbindingen} {advies.verbindingen === 1 ? 'verbinding' : 'verbindingen'}</p>}
      </>}
    </section></Paneel>
  )
}
