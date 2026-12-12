// Downloaded: alles wat de server heeft gedownload, naar voorbeeld van onze eigen webspeler-plugin voor Start.
import { useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { Alert, Badge, Button, Card, Form, Nav, ProgressBar } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'
import { api, haal } from '@/api/client'
import type { DownloadStatus } from '@/api/typen'
import { grootte } from '@/onderdelen/opmaak'
import { useSabIngebouwd } from '@/onderdelen/pluginActies'
import { usePluginVoorkeuren } from '@/onderdelen/pluginVoorkeuren'
import { useMuziekspeler, type Spoor } from '@/onderdelen/muziek/context'
import { bewaarAls } from '@/onderdelen/uitpakken'
import { Downloads as SabWachtrij } from '@/views/downloads/sabnzbd/Downloads'
import LeesVenster from '../detail/LeesVenster'
import { LEESBAAR, maakLeesbaar, type Open } from '../detail/openBoek'

type Item = { id: string; spot: string | null; titel: string; bytes: number; datum: string; status: DownloadStatus; bestanden: { nr: number; naam: string; grootte: number }[] }
type Overzicht = { vrij: number; items: Item[] }
type Soort = 'film' | 'serie' | 'audio' | 'boek' | 'afbeelding' | 'overig'
// nr null: een video-download zonder bestandenlijst; verwijderen gaat dan voor het geheel.
type Kaart = { item: Item; nr: number | null; naam: string; bytes: number; soort: Soort }

const SOORTEN: Record<Soort, string> = { film: 'Film', serie: 'Serie', audio: 'Audio', boek: 'Boek', afbeelding: 'Afbeelding', overig: 'Overig' }
const FILTERS: [Soort | 'alles', string][] = [['alles', 'Alle titels'], ['film', 'Films'], ['serie', 'Series'], ['audio', 'Audio'], ['boek', 'Boeken'], ['afbeelding', 'Afbeeldingen'], ['overig', 'Overig']]
const VIDEO = /\.(mkv|mp4|m4v|avi|ts|m2ts|webm|mov|wmv|mpg)$/i

function soortVan(naam: string): Soort | null {
  if (/(^|[^a-z])sample([^a-z]|$)/i.test(naam)) return null
  if (VIDEO.test(naam)) return /(^|[^a-z0-9])(s\d{1,2}[ ._-]?e\d{1,3}|\d{1,2}x\d{2,3})(?!\d)/i.test(naam) ? 'serie' : 'film'
  if (/\.(mp3|flac|m4a|aac|ogg|opus|wav)$/i.test(naam)) return 'audio'
  if (/\.(pdf|epub|cbr|cbz|mobi|azw3?)$/i.test(naam)) return 'boek'
  if (/\.(jpe?g|png|gif|webp|bmp|tiff?)$/i.test(naam)) return 'afbeelding'
  if (/\.(zip|rar|7z|tar|gz|iso|nzb)$/i.test(naam)) return 'overig'
  return null
}

function kaartenVan(item: Item): Kaart[] {
  if (item.status.fase !== 'klaar') return []
  if (!item.bestanden.length) return item.status.video ? [{ item, nr: null, naam: item.status.video, bytes: item.bytes, soort: soortVan(item.status.video) ?? 'film' }] : []
  const kaarten = item.bestanden.flatMap((b) => { const soort = soortVan(b.naam); return soort ? [{ item, nr: b.nr, naam: b.naam, bytes: b.grootte, soort }] : [] })
  // Niets herkenbaars: toch tonen, anders kun je de ruimte niet terugkrijgen.
  return kaarten.length ? kaarten : [{ item, nr: null, naam: item.titel, bytes: item.bytes, soort: 'overig' }]
}

const verwijder = async (adres: string) => {
  const antwoord = await fetch(adres, { method: 'DELETE' })
  if (!antwoord.ok) throw new Error('Verwijderen is mislukt. Staat het bestand nog open?')
}
const downloadAdres = (id: string) => `/api/download/${encodeURIComponent(id)}`
const titelVan = (k: Kaart) => k.naam.replace(/\.[a-z0-9]{2,5}$/i, '')

const DownloadedPagina = () => {
  const navigeer = useNavigate()
  const { speel } = useMuziekspeler()
  const sab = useSabIngebouwd()
  const boekenVoorkeur = usePluginVoorkeuren('boekenlezer')
  const lezenAan = boekenVoorkeur.data?.waarden.lezenAan !== false
  const [adresbalk, zetAdresbalk] = useSearchParams()
  const tab = adresbalk.get('tab') === 'wachtrij' ? 'wachtrij' : 'klaar'
  const [filter, setFilter] = useState<Soort | 'alles'>('alles')
  const [zoek, setZoek] = useState('')
  const [melding, setMelding] = useState('')
  const [bezig, setBezig] = useState('')
  const [open, setOpen] = useState<Open | null>(null)
  const q = useQuery({
    queryKey: ['downloads'], queryFn: () => haal<Overzicht>('/api/download'), staleTime: 0,
    refetchInterval: (s) => (s.state.data?.items.some((i) => !['klaar', 'fout'].includes(i.status.fase)) ? 2000 : 10_000),
  })
  const items = q.data?.items ?? []
  const kaarten = items.flatMap(kaartenVan)
  const zichtbaar = kaarten.filter((k) => (filter === 'alles' || k.soort === filter) && `${k.naam} ${k.item.titel}`.toLowerCase().includes(zoek.trim().toLowerCase()))
  const onaf = items.filter((i) => i.status.fase !== 'klaar')

  const adres = (k: Kaart) => (k.nr === null ? api.downloadStreamUrl(k.item.id) : api.downloadBestandUrl(k.item.id, k.nr))
  const hoes = (i: Item) => (i.spot ? `/api/spots/${encodeURIComponent(i.spot)}/afbeelding?breedte=400` : '')

  const doe = async (werk: () => Promise<void>) => {
    setMelding('')
    try { await werk() } catch (e) { setMelding((e as Error).message) } finally { setBezig(''); void q.refetch() }
  }

  const openKaart = (k: Kaart) => {
    if (k.soort === 'film' || k.soort === 'serie') {
      const params = new URLSearchParams({ titel: k.item.titel, naam: titelVan(k) })
      if (k.nr !== null) params.set('bestand', k.naam)
      void navigeer(`/afspelen/${encodeURIComponent(k.item.id)}?${params}`)
    } else if (k.soort === 'audio') {
      // De andere nummers uit dezelfde download spelen daarna vanzelf.
      const nummers = kaarten.filter((x) => x.item.id === k.item.id && x.soort === 'audio')
      const sporen: Spoor[] = nummers.map((x) => ({ id: adres(x), src: adres(x), nzbId: x.item.id, bestand: x.naam, titel: titelVan(x), hoes: hoes(x.item) }))
      speel(sporen, nummers.findIndex((x) => x.nr === k.nr))
    } else if (lezenAan && LEESBAAR.test(k.naam)) {
      setBezig(adres(k))
      void doe(async () => {
        const antwoord = await fetch(adres(k))
        if (!antwoord.ok) throw new Error('Dit bestand kon niet worden geopend.')
        setOpen(await maakLeesbaar(k.naam, await antwoord.blob()))
      })
    } else if (k.nr !== null) bewaarAls(adres(k), k.naam)
    else bewaarAls(api.downloadZipUrl(k.item.id, k.item.titel), `${k.item.titel}.zip`)
  }

  const wis = (k: Kaart) => {
    if (!window.confirm(`Definitief verwijderen?\n\n${k.naam}`)) return
    void doe(() => verwijder(k.nr === null ? downloadAdres(k.item.id) : `${downloadAdres(k.item.id)}/bestanden/${k.nr}?naam=${encodeURIComponent(k.naam)}`))
  }

  const wisAlles = () => {
    if (!window.confirm('Alle downloads definitief verwijderen, ook buiten het huidige filter? Downloads die nog bezig zijn blijven staan.')) return
    void doe(async () => {
      for (const i of items) if (['klaar', 'fout'].includes(i.status.fase)) await verwijder(downloadAdres(i.id))
    })
  }

  const actie = (k: Kaart) => (k.soort === 'film' || k.soort === 'serie' || k.soort === 'audio' ? 'Afspelen' : lezenAan && LEESBAAR.test(k.naam) ? 'Lezen' : 'Opslaan')

  return (
    <div className="content-wrapper">
      <PageMeta title="Downloaded" />
      <div className="d-flex flex-wrap align-items-center gap-3 mb-3">
        <h1 className="subheader-title mb-0">Downloaded</h1>
        {q.data && <span className="text-muted">{grootte(items.reduce((som, i) => som + i.bytes, 0))} in Downloads · {grootte(q.data.vrij)} vrij</span>}
        {tab === 'klaar' && <><Button size="sm" variant="outline-danger" disabled={!items.length} onClick={wisAlles}>Alles verwijderen</Button>
        <Form.Control size="sm" type="search" className="ms-auto" style={{ maxWidth: '14rem' }} placeholder="Zoeken in downloads" aria-label="Zoeken in downloads" value={zoek} onChange={(e) => setZoek(e.target.value)} /></>}
      </div>
      <Nav variant="tabs" className="mb-3" activeKey={tab} onSelect={(k) => zetAdresbalk(k === 'wachtrij' ? { tab: 'wachtrij' } : {}, { replace: true })}>
        <Nav.Item><Nav.Link as="button" type="button" eventKey="klaar">Gedownload</Nav.Link></Nav.Item>
        <Nav.Item><Nav.Link as="button" type="button" eventKey="wachtrij">Wachtrij {onaf.length > 0 && <Badge bg="primary">{onaf.length}</Badge>}</Nav.Link></Nav.Item>
      </Nav>

      {melding && <Alert variant="danger">{melding}</Alert>}
      {q.isPending && <p role="status">Downloads lezen…</p>}
      {q.isError && <Alert variant="danger">{q.error.message}</Alert>}

      {tab === 'wachtrij' ? (
        <>
          <h2 className="h5">Op deze server</h2>
          {q.data && !onaf.length && <Card body>Er wordt niets gedownload.</Card>}
        {onaf.map((i) => (
          <Card key={i.id} body className="mb-2">
            <div className="d-flex align-items-center gap-3">
              <div className="flex-grow-1 text-break">
                <strong>{i.titel}</strong>
                <div className="small text-muted">{i.status.fase === 'fout' ? i.status.melding || 'Mislukt' : `${i.status.fase} ${i.status.procent}%`}</div>
                {i.status.fase !== 'fout' && <ProgressBar now={i.status.procent} />}
              </div>
              <Button size="sm" variant="outline-danger" onClick={() => { if (window.confirm(`Verwijderen?\n\n${i.titel}`)) void doe(() => verwijder(downloadAdres(i.id))) }}>{i.status.fase === 'fout' ? 'Verwijderen' : 'Stoppen'}</Button>
            </div>
          </Card>
        ))}
          {sab && <div className="oud-scherm mt-4" data-bs-theme="dark"><SabWachtrij /></div>}
        </>
      ) : (
        <>
        <div className="d-flex flex-wrap gap-2 mb-3" role="group" aria-label="Soort">
          {FILTERS.map(([id, naam]) => <Button key={id} size="sm" variant={filter === id ? 'primary' : 'outline-primary'} aria-pressed={filter === id} onClick={() => setFilter(id)}>{naam}</Button>)}
        </div>
        {q.data && !zichtbaar.length && <Card body>Geen passende downloads gevonden.</Card>}
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(min(100%, 13rem), 1fr))', gap: '0.75rem' }}>
          {zichtbaar.map((k) => (
            <Card key={`${k.item.id}/${k.nr}`} className="text-white overflow-hidden shadow-sm" style={{ aspectRatio: '2 / 3', background: '#1f2430' }}>
              {hoes(k.item) && <img src={hoes(k.item)} alt="" loading="lazy" className="position-absolute w-100 h-100" style={{ objectFit: 'cover' }} onError={(e) => { e.currentTarget.style.display = 'none' }} />}
              <div className="position-absolute w-100 h-100" style={{ background: 'linear-gradient(to top, #000f, #000a 25%, transparent 65%)' }} />
              <button type="button" className="position-absolute w-100 h-100 border-0 bg-transparent" aria-label={`${actie(k)}: ${titelVan(k)}`} disabled={bezig !== ''} onClick={() => openKaart(k)} />
              <div className="position-relative d-flex justify-content-between p-2 pe-none"><Badge bg="dark">{SOORTEN[k.soort]}</Badge><Badge bg="dark">{grootte(k.bytes)}</Badge></div>
              <div className="position-relative mt-auto p-2">
                <h2 className="h6 text-white text-break pe-none" title={k.item.titel}>{titelVan(k)}</h2>
                <div className="d-flex justify-content-between gap-2">
                  <Button size="sm" disabled={bezig !== ''} onClick={() => openKaart(k)}>{bezig === adres(k) ? 'Ophalen…' : actie(k)}</Button>
                  <Button size="sm" variant="outline-light" onClick={() => wis(k)}>Verwijderen</Button>
                </div>
              </div>
            </Card>
          ))}
        </div>
        </>
      )}
      <LeesVenster open={open} sluit={() => setOpen(null)} />
    </div>
  )
}

export default DownloadedPagina
