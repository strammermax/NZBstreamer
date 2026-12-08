// Detailpagina in de opzet van de profielpagina van de template.
// De werking (afspelen, NZB, SABnzbd, blokkeren) komt uit het oude scherm.
import { useEffect, useState } from 'react'
import { useNavigate, useParams, useSearchParams } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Badge, Button, Card, Form, Modal, Nav, Spinner } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'
import { api, ApiFout } from '@/api/client'
import { metadataBeschikbaar, metadataNietBeschikbaar } from '@/api/metadataSessie'
import type { SpotVolledig } from '@/api/typen'
import { grootte } from '@/onderdelen/opmaak'
import { UsenetBeschikbaarheid } from '@/onderdelen/UsenetBeschikbaarheid'
import { BibliotheekKnop } from '@/onderdelen/BibliotheekKnop'
import CastEnMeer from './CastEnMeer'
import Steam from './Steam'
import Bestanden from './Bestanden'
import PluginActieKnoppen from '@/onderdelen/PluginActieKnoppen'
import { useSabIngebouwd } from '@/onderdelen/pluginActies'
import Muziek from './Muziek'
import Boeken from './Boeken'
import Afleveringen from './Afleveringen'
import Seizoenen from './Seizoenen'
import CompleetLabel from './CompleetLabel'
import SpotDownloadKnoppen from '@/views/spots/SpotDownloadKnoppen'
import { waarschuw } from '@/views/spots/waarschuw'
import Verplaatsbaar from '@/components/Verplaatsbaar'
import ComponentCard from '@/components/ComponentCard'
import { nzbOpnieuwProberen } from './nzbRetry'

const datum = (iso: string) => new Date(iso).toLocaleString('nl-NL', { dateStyle: 'medium', timeStyle: 'short' })

const Icoon = ({ naam }: { naam: string }) => (
  <svg className="sa-icon knop-icoon" aria-hidden="true">
    <use href={`/icons/sprite.svg#${naam}`}></use>
  </svg>
)

function soort(f: SpotVolledig) {
  if (f.categorie === 1) return 'Muziek'
  if (f.categorie === 2) return 'Spellen'
  if (f.categorie === 3) return 'Apps'
  if (f.subCats.includes('z1')) return 'Series'
  if (f.subCats.includes('z2')) return 'Boeken'
  if (f.subCats.includes('z3')) return 'Erotiek'
  return 'Films'
}

// Volgorde van de lijst waar je vandaan kwam, voor Vorige en Volgende.
function buren(id: string): [string | undefined, string | undefined] {
  try {
    const lijst = JSON.parse(sessionStorage.getItem('spotlijst') ?? '[]') as string[]
    const i = lijst.indexOf(id)
    return i < 0 ? [undefined, undefined] : [lijst[i - 1], lijst[i + 1]]
  } catch {
    return [undefined, undefined]
  }
}

type Blokkade = { spotterId: string; poster: string; soort: 'spot' | 'reactie' }

const DetailPagina = () => {
  const { id = '' } = useParams()
  const spot = useQuery({ queryKey: ['spot', id], queryFn: () => api.spot(id), retry: false })
  if (spot.isPending) return <div className="content-wrapper text-center py-5"><Spinner animation="border" variant="primary" role="status" /></div>
  if (spot.isError)
    return (
      <div className="content-wrapper">
        <Alert variant="danger">{spot.error.message || 'De spot kon niet worden geladen.'}</Alert>
        <Button onClick={() => history.back()}>Terug</Button>
      </div>
    )
  return <Inhoud key={id} id={id} f={spot.data} />
}

const Inhoud = ({ id, f }: { id: string; f: SpotVolledig }) => {
  const navigeer = useNavigate()
  const cache = useQueryClient()
  const [adres] = useSearchParams()
  const groep = adres.get('groep') ?? undefined
  // Bij muziek, boeken en series staat de lijst met nummers, boeken of afleveringen vooraan en meteen open.
  const isSerie = soort(f) === 'Series'
  const isBoek = soort(f) === 'Boeken'
  const [tab, setTab] = useState(f.categorie === 1 ? 'muziek' : isBoek ? 'boeken' : isSerie ? 'afleveringen' : 'over')
  const [blokkade, setBlokkade] = useState<Blokkade | null>(null)
  const [reden, setReden] = useState('')
  const [geenBeeld, setGeenBeeld] = useState(false)
  const [extern, setExtern] = useState(false)
  const [vorige, volgende] = buren(id)

  const metadata = useQuery({
    queryKey: ['spot-info-detail', id],
    queryFn: async () => {
      try {
        return await api.spotsInfo([id])
      } catch (error) {
        if (error instanceof ApiFout && error.status === 503) metadataNietBeschikbaar()
        throw error
      }
    },
    enabled: metadataBeschikbaar(),
    retry: false,
  })
  const info = metadata.data?.find((r) => r.messageId === id)?.info ?? null
  const reacties = useQuery({ queryKey: ['spot-reacties', id], queryFn: () => api.spotReacties(id), retry: false })
  const sab = useSabIngebouwd()
  const versies = useQuery({ queryKey: ['spot-versies', groep], queryFn: () => api.spots({ groep, perPagina: 100 }), enabled: Boolean(groep), retry: false })
  // De NZB wordt pas opgehaald als je het tabblad Bestanden opent.
  const bestanden = useQuery({ queryKey: ['spot-nzb', id], queryFn: () => api.spotNzb(id), enabled: (tab === 'bestanden' || tab === 'muziek' || tab === 'boeken' || tab === 'afleveringen') && f.nzb.length > 0, retry: nzbOpnieuwProberen, retryDelay: poging => Math.min(800 * 2 ** poging, 4000) })
  const nfo = useQuery({
    queryKey: ['spot-nfo', id],
    queryFn: async () => {
      const antwoord = await fetch(`/api/spots/${encodeURIComponent(id)}/nfo`, { headers: { Accept: 'text/plain' } })
      if (!antwoord.ok) {
        let melding = `Ruwe NFO ophalen mislukt (${antwoord.status}).`
        try { melding = (await antwoord.json()).melding ?? melding } catch {}
        throw new ApiFout(antwoord.status, melding)
      }
      return antwoord.text()
    },
    enabled: tab === 'nfo',
    retry: false,
  })

  const titel = info?.titel ?? f.titel
  const spotAdres = (ander: string) => `/detail/${encodeURIComponent(ander)}`

  const actie = useMutation({
    mutationFn: async (wat: 'afspelen' | 'download' | 'sab') => {
      const nzb = await api.spotNzb(id)
      if (wat === 'download') window.location.href = api.nzbBestandUrl(nzb.id)
      else if (wat === 'afspelen') {
        const params = new URLSearchParams({ titel, spot: id, naam: f.titel })
        if (info?.jaar) params.set('jaar', String(info.jaar))
        if (info?.tmdbId) params.set('tmdb', String(info.tmdbId))
        if (info?.imdbId) params.set('imdb', info.imdbId)
        void navigeer(`/afspelen/${encodeURIComponent(nzb.id)}?${params}`)
      } else return `Verzonden naar SABnzbd: ${(await api.sabnzbdNzbToevoegen(nzb.id)).naam}`
    },
  })
  const blokkeren = useMutation({
    mutationFn: (doel: Blokkade) => api.spotterBlokkeren({ spotterId: doel.spotterId, poster: doel.poster, ...(reden.trim() ? { reden: reden.trim() } : {}) }),
    onSuccess: async (_d, doel) => {
      await cache.invalidateQueries({ queryKey: ['spots'] })
      if (doel.soort === 'spot') void navigeer('/')
      else await cache.invalidateQueries({ queryKey: ['spot-reacties', id] })
      setBlokkade(null)
      setReden('')
    },
  })

  // Escape sluit de pagina, pijltjes bladeren.
  useEffect(() => {
    const toets = (e: KeyboardEvent) => {
      const doel = e.target instanceof HTMLElement ? e.target : null
      if (blokkade || doel?.closest('input, textarea, select')) return
      if (e.key === 'ArrowLeft' && vorige) void navigeer(spotAdres(vorige), { replace: true })
      if (e.key === 'ArrowRight' && volgende) void navigeer(spotAdres(volgende), { replace: true })
      if (e.key === 'Escape') history.back()
    }
    window.addEventListener('keydown', toets)
    return () => window.removeEventListener('keydown', toets)
  }, [vorige, volgende, blokkade])

  const intern = f.afbeelding.length > 0
  const beeld = intern ? api.spotAfbeeldingUrl(id, 400) : extern ? f.afbeeldingUrl : info?.poster ?? null
  const origineel = intern ? api.spotAfbeeldingUrl(id) : f.afbeeldingUrl
  const website = f.website && /^https?:\/\//i.test(f.website) ? f.website : null
  // Afspelen en de bibliotheek alleen bij video, net als in de lijst; boeken, muziek en apps alleen downloaden.
  const isVideo = ['Films', 'Series', 'Erotiek'].includes(soort(f))
  const geenNzb = !f.nzb.length || actie.isPending
  const andere = versies.data?.spots.filter((v) => v.messageId !== id) ?? []
  const cijfer = info?.waardering != null ? info.waardering.toLocaleString('nl-NL', { maximumFractionDigits: 1 }) : null

  const bladerKnoppen = (
    <>
      <Button variant="outline-secondary" size="sm" disabled={!vorige} onClick={() => void navigeer(spotAdres(vorige!), { replace: true })}><Icoon naam="chevron-left" /> Vorige</Button>
      <Button variant="outline-secondary" size="sm" disabled={!volgende} onClick={() => void navigeer(spotAdres(volgende!), { replace: true })}>Volgende <Icoon naam="chevron-right" /></Button>
    </>
  )
  const blokkeerKnop = f.spotterId && (
    <Button variant="outline-danger" size="sm" onClick={() => setBlokkade({ spotterId: f.spotterId!, poster: f.poster, soort: 'spot' })}><Icoon naam="slash" /> Blokkeer spotter</Button>
  )

  return (
    <div className="content-wrapper detail">
      <PageMeta title={titel} />

      {/* kop: categorie, titel — rechts bladeren en sluiten */}
      <div className="d-flex flex-wrap align-items-center gap-2 mb-2">
        <Badge bg="primary">{soort(f)}</Badge>
        <h1 className="h4 fw-bold mb-0 me-auto min-w-0">{titel}{info?.jaar ? <span className="text-muted fw-normal"> ({info.jaar})</span> : null}</h1>
        <div className="d-flex gap-2 flex-shrink-0">
          {bladerKnoppen}
          <Button variant="outline-secondary" size="sm" aria-label="Sluiten" onClick={() => history.back()}><Icoon naam="x" /></Button>
        </div>
      </div>

      {andere.length > 0 && (
        <div className="d-flex flex-wrap align-items-center gap-2 mb-2">
          <span className="text-muted">Ook beschikbaar als:</span>
          {andere.slice(0, 8).map((v) => (
            <Button key={v.messageId} variant="outline-primary" size="sm" title={v.titel} onClick={() => void navigeer(`${spotAdres(v.messageId)}?groep=${encodeURIComponent(groep!)}`)}>
              {/2160p|1080p|720p/i.exec(v.titel)?.[0] ?? 'Versie'} ({grootte(v.grootte)})
            </Button>
          ))}
        </div>
      )}

      {/* gegevensbalk — rechts afspelen, bibliotheek, downloaden en trailer */}
      <Card className="mb-3 shadow-sm">
        <Card.Body className="d-flex flex-wrap align-items-center gap-3 py-2">
          <span><Icoon naam="user" /> <span className="text-muted">Spotter</span>{' '}
            <Button variant="link" className="p-0 align-baseline" onClick={() => void navigeer(`/?q=${encodeURIComponent(f.poster)}`)}>{f.poster}</Button></span>
          <span><Icoon naam="box" /> <span className="text-muted">Grootte</span> {grootte(f.grootte)}</span>
          <span><Icoon naam="calendar" /> <span className="text-muted">Datum</span> {datum(f.datum)}</span>
          <span><Icoon naam="message-circle" /> <span className="text-muted">Reacties</span> {reacties.data?.length ?? '…'}</span>
          {website && <a href={website} target="_blank" rel="noopener noreferrer">Website</a>}
          {info?.imdbId && <a href={`https://www.imdb.com/title/${encodeURIComponent(info.imdbId)}/`} target="_blank" rel="noreferrer">IMDb</a>}
          {blokkeerKnop}
          <div className="d-flex flex-wrap align-items-center gap-2 ms-auto">
            {isVideo && <Button variant="success" size="sm" disabled={geenNzb} onClick={() => actie.mutate('afspelen')}><Icoon naam="play" /> Afspelen</Button>}
            {isVideo && <span className="detail-oud"><BibliotheekKnop spotId={id} /></span>}
            <Button variant="outline-primary" size="sm" disabled={geenNzb} onClick={() => actie.mutate('download')}><Icoon naam="download" /> NZB</Button>
            {sab && <Button variant="primary" size="sm" disabled={geenNzb} onClick={() => actie.mutate('sab')}><Icoon naam="zap" /> SABnzbd</Button>}
            {f.nzb.length > 0 && <PluginActieKnoppen messageId={id} categorie={f.categorie} />}
            {f.nzb.length > 0 && <SpotDownloadKnoppen spot={{ messageId: id, titel: f.titel }} info={info ?? null} video={false} meld={(tekst) => waarschuw(f.titel, tekst)} />}
            {info?.trailer && <Button variant="outline-danger" size="sm" href={info.trailer} target="_blank" rel="noopener noreferrer"><Icoon naam="video" /> Trailer</Button>}
          </div>
        </Card.Body>
      </Card>
      {f.categorie === 2 && <Steam id={id} />}

      {actie.isPending && <p role="status">NZB ophalen…</p>}
      {actie.isError && <Alert variant="danger">{actie.error.message || 'De NZB kon niet worden opgehaald.'}</Alert>}
      {actie.data && <Alert variant="success">{actie.data}</Alert>}

      {/* twee kolommen; elk blok kun je naar boven, beneden of de andere kolom slepen */}
      <Verplaatsbaar
        opslag="nzbs_detail_volgorde"
        kolommen={[
          { naam: 'boven', breedte: { xs: 12 }, standaard: [], className: 'zone' },
          { naam: 'links', breedte: { lg: 4, xxl: 3 }, standaard: ['poster'] },
          { naam: 'rechts', breedte: { lg: 8, xxl: 9 }, standaard: ['seizoenen', 'cast', 'meer', 'inhoud', 'reacties'] },
          { naam: 'onder', breedte: { xs: 12 }, standaard: [], className: 'zone zone-onder' },
        ]}
        blokken={{
          poster: (
            <Card className="detail-poster shadow-sm">
              <Card.Body className="p-0">
                {beeld && !geenBeeld ? (
                  <a href={origineel ?? beeld} target="_blank" rel="noopener noreferrer" title="Originele afbeelding openen">
                    <img src={intern ? api.spotAfbeeldingUrl(id) : beeld} alt={`Afbeelding: ${f.titel}`} onError={() => setGeenBeeld(true)} />
                  </a>
                ) : (
                  <div className="detail-leeg" role="img" aria-label="Geen afbeelding">{f.titel.charAt(0).toUpperCase()}</div>
                )}
                {!intern && f.afbeeldingUrl && !extern && <Button variant="link" size="sm" onClick={() => { setGeenBeeld(false); setExtern(true) }}>Externe afbeelding tonen</Button>}
              </Card.Body>
              <Card.Footer className="sleepgreep d-flex flex-wrap gap-2 text-start" title="Sleep om de poster te verplaatsen">
                {cijfer && <Badge bg="warning" text="dark" title={info?.stemmen != null ? `${info.stemmen.toLocaleString('nl-NL')} stemmen` : undefined}><Icoon naam="star" /> {cijfer}</Badge>}
                {f.geverifieerd && <Badge bg="success">Geverifieerd</Badge>}
                <CompleetLabel spotId={id} />
                {info?.genres.map((g) => <Badge key={g} bg="secondary">{g}</Badge>)}
              </Card.Footer>
            </Card>
          ),
          seizoenen: isSerie && <Seizoenen id={id} titel={f.titel} />,
          cast: f.categorie === 0 && <CastEnMeer id={id} deel="cast" />,
          meer: f.categorie === 0 && <CastEnMeer id={id} deel="meer" />,
          inhoud: (

            <ComponentCard title={<h2>Inhoud <span className="fw-300"><i>{tab === 'bestanden' ? 'Bestanden in NZB' : tab === 'muziek' ? 'Muziek' : tab === 'boeken' ? 'Boeken' : tab === 'afleveringen' ? 'Afleveringen' : tab === 'nfo' ? 'Ruwe NFO' : 'Beschrijving'}</i></span></h2>} toolbox zonderSluiten onthoud="nzbs_paneel_inhoud">
              <div className="panel-content detail-tabkaart">
              <div className="d-flex flex-wrap align-items-end border-bottom">
                <Nav variant="tabs" activeKey={tab} onSelect={(k) => setTab(k ?? 'over')} className="me-auto">
                  {f.categorie === 1 && <Nav.Item><Nav.Link as="button" type="button" eventKey="muziek"><Icoon naam="music" /> Muziek</Nav.Link></Nav.Item>}
                  {isBoek && <Nav.Item><Nav.Link as="button" type="button" eventKey="boeken"><Icoon naam="book-open" /> Boeken</Nav.Link></Nav.Item>}
                  {isSerie && <Nav.Item><Nav.Link as="button" type="button" eventKey="afleveringen"><Icoon naam="tv" /> Afleveringen</Nav.Link></Nav.Item>}
                  <Nav.Item><Nav.Link as="button" type="button" eventKey="over"><Icoon naam="file-text" /> Beschrijving</Nav.Link></Nav.Item>
                  <Nav.Item><Nav.Link as="button" type="button" eventKey="bestanden"><Icoon naam="folder" /> Bestanden in NZB</Nav.Link></Nav.Item>
                  <Nav.Item><Nav.Link as="button" type="button" eventKey="nfo"><Icoon naam="file" /> Ruwe NFO</Nav.Link></Nav.Item>
                </Nav>
                <div className="detail-oud"><UsenetBeschikbaarheid key={id} spotId={id} /></div>
              </div>
              <div className="detail-inhoud border border-top-0 rounded-bottom p-3">
                {tab === 'over' && (
                  <>
                    {info?.overzicht && <p>{info.overzicht}</p>}
                    <p className="detail-tekst mb-0">
                      {(f.beschrijving || 'Geen beschrijving.').split(/(https?:\/\/[^\s]+)/g).map((deel, i) =>
                        /^https?:\/\//.test(deel) ? <a key={i} href={deel} target="_blank" rel="noopener noreferrer">{deel}</a> : deel)}
                    </p>
                  </>
                )}
                {tab === 'muziek' && <Muziek nzb={bestanden.data} hoes={api.spotAfbeeldingUrl(id)} laden={bestanden.isLoading} mislukt={bestanden.isError} />}
                {tab === 'boeken' && <Boeken nzb={bestanden.data} hoes={api.spotAfbeeldingUrl(id)} laden={bestanden.isLoading} mislukt={bestanden.isError} />}
                {tab === 'afleveringen' && <Afleveringen nzb={bestanden.data} titel={info?.titel ?? f.titel} laden={bestanden.isLoading} mislukt={bestanden.isError} />}
                {tab === 'bestanden' && (
                  <>
                    {!f.nzb.length && <p>Deze spot heeft geen NZB.</p>}
                    {bestanden.isLoading && <p role="status">NZB ophalen…</p>}
                    {bestanden.isError && <Alert variant="danger">{bestanden.error.message}</Alert>}
                    {bestanden.data && <Bestanden key={bestanden.data.id} nzb={bestanden.data} sab={sab} />}
                  </>
                )}
                {tab === 'nfo' && (
                  <section aria-labelledby="ruwe-nfo-titel">
                    <h2 id="ruwe-nfo-titel" className="visually-hidden">Ruwe NFO</h2>
                    {nfo.isLoading && <p role="status">Ruwe NFO ophalen…</p>}
                    {nfo.isError && <Alert variant="danger">{nfo.error.message || 'Ruwe NFO kon niet worden geladen.'}</Alert>}
                    {nfo.data !== undefined && <pre style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{nfo.data}</pre>}
                  </section>
                )}
              </div>
              </div>
            </ComponentCard>
          ),
          reacties: (
            <ComponentCard title={<h2>Reacties <span className="fw-light"><i>{reacties.data?.length ?? '…'}</i></span></h2>} toolbox zonderSluiten onthoud="nzbs_paneel_reacties">
              <div className="panel-content">
                {reacties.isError && <p role="alert">Reacties konden niet worden geladen.</p>}
                {reacties.data?.length === 0 && <p className="mb-0">Nog geen reacties.</p>}
                <ul className="list-group list-group-flush">
                  {reacties.data?.map((r) => (
                    <li key={r.messageId} className="list-group-item">
                      <div className="d-flex gap-2 align-items-center">
                        <strong>{r.poster}</strong><small className="text-muted">{datum(r.datum)}</small>
                        {r.spotterId && <Button variant="link" size="sm" className="ms-auto text-danger" onClick={() => setBlokkade({ spotterId: r.spotterId!, poster: r.poster, soort: 'reactie' })}>Blokkeer</Button>}
                      </div>
                      <p className="detail-tekst mb-0">{r.tekst || 'Reactietekst nog niet beschikbaar.'}</p>
                    </li>
                  ))}
                </ul>
              </div>
            </ComponentCard>
          ),
        }}
      />


      <Modal show={blokkade !== null} onHide={() => setBlokkade(null)} centered>
        <Modal.Header closeButton><Modal.Title>Spotter blokkeren</Modal.Title></Modal.Header>
        <Modal.Body>
          <p>Alle spots en reacties van {blokkade?.poster} ({blokkade?.spotterId}) verbergen?</p>
          <Form.Label htmlFor="blokkeer-reden">Reden (optioneel)</Form.Label>
          <Form.Control id="blokkeer-reden" value={reden} onChange={(e) => setReden(e.target.value)} />
          {blokkeren.isError && <Alert variant="danger" className="mt-2 mb-0">{blokkeren.error.message || 'Blokkeren mislukt.'}</Alert>}
        </Modal.Body>
        <Modal.Footer>
          <Button variant="secondary" onClick={() => setBlokkade(null)}>Annuleren</Button>
          <Button variant="danger" disabled={blokkeren.isPending} onClick={() => blokkade && blokkeren.mutate(blokkade)}>Blokkeren</Button>
        </Modal.Footer>
      </Modal>
    </div>
  )
}

export default DetailPagina
