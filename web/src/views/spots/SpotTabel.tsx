// De lijstweergave van het overzicht: één regel per spot, met dezelfde knoppen als de kaart.
import { Link, useSearchParams } from 'react-router'
import { Badge, Button, Card, Dropdown, Form, Table } from 'react-bootstrap'
import type { SpotWeergaveInstellingen } from '@/views/spots/filterState/weergaveInstellingen'
import { datum, grootte, soort } from './soort'
import type { FilmInfo, Spot } from './types'
import { useNzbActie } from './useNzbActie'
import { waarschuw } from './waarschuw'
import SpotDownloadKnoppen from './SpotDownloadKnoppen'
import PluginActieKnoppen from '@/onderdelen/PluginActieKnoppen'
import { useEffect, useRef, type ReactNode } from 'react'
import Sortable from 'sortablejs'
import { isNieuweSpot } from './spotNieuw'

// Extra kolommen die je zelf aan de lijst kunt toevoegen.
const EXTRA: { id: string; naam: string; waarde: (spot: Spot) => string | number }[] = [
  { id: 'categorie', naam: 'Categorie', waarde: (s) => soort(s).naam },
  { id: 'resolutie', naam: 'Resolutie', waarde: (s) => /2160p|1080p|720p|576p|480p/i.exec(s.titel)?.[0].toLowerCase() ?? '' },
  { id: 'versies', naam: 'Versies', waarde: (s) => s.versies ?? 1 },
  { id: 'tag', naam: 'Tag', waarde: (s) => s.tag ?? '' },
  { id: 'spottercijfer', naam: 'Cijfer spotters', waarde: (s) => s.waardering?.toLocaleString('nl-NL', { maximumFractionDigits: 1 }) ?? '' },
]
const STANDAARDKOLOMMEN = [['imdb', 'Cijfer'], ['reacties', 'Reacties'], ['grootte', 'Grootte'], ['afzender', 'Spotter'], ['datum', 'Datum']] as const

// De kolommen tussen Titel en de knoppen; je sleept ze in een eigen volgorde.
const VOLGORDE: string[] = [...STANDAARDKOLOMMEN.map(([id]) => id), ...EXTRA.map((k) => k.id)]

function cel(kolom: string, spot: Spot, info: FilmInfo | null): ReactNode {
  switch (kolom) {
    case 'imdb': return info?.waardering ? <Badge bg="warning" text="dark">★ {info.waardering.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}</Badge> : null
    case 'reacties': return spot.reacties || ''
    case 'grootte': return grootte(spot.grootte)
    case 'afzender': return spot.poster
    case 'datum': return datum(spot.datum)
    default: return EXTRA.find((k) => k.id === kolom)?.waarde(spot)
  }
}
const celKlasse = (kolom: string) => (kolom === 'reacties' || kolom === 'grootte' ? 'text-end text-nowrap' : kolom === 'afzender' ? 'text-break' : 'text-nowrap')

type RijProps = { kolommen: string[]; spot: Spot; info: FilmInfo | null; bewaard: boolean; favorieteSpotter: boolean; sab: boolean; wisselBewaard: (id: string) => void; wisselSpotter: (id: string) => void }

const Icoon = ({ naam, kleur }: { naam: string; kleur?: string }) => (
  <svg className="sa-icon kaart-icoon" style={kleur ? { color: kleur, stroke: kleur } : undefined} aria-hidden="true"><use href={`/icons/sprite.svg#${naam}`}></use></svg>
)

const Rij = ({ spot, info, bewaard, favorieteSpotter, sab, wisselBewaard, wisselSpotter, kolommen }: RijProps) => {
  const { doe, bezig, melding } = useNzbActie(spot.messageId)
  const s = soort(spot)
  const video = ['Films', 'Series', 'Erotiek'].includes(s.naam)
  const id = encodeURIComponent(spot.messageId)
  return (
    <tr>
      <td className="spotlijst-beeld">
        <img src={`/api/spots/${id}/afbeelding?breedte=200`} alt="" loading="lazy" onError={(e) => { e.currentTarget.style.visibility = 'hidden' }} />
      </td>
      <td className="text-break">
        <Link className="fw-bold" to={`/detail/${id}${spot.groep && (spot.versies ?? 0) > 1 ? `?groep=${encodeURIComponent(spot.groep)}` : ''}`}>{spot.titel}</Link>
        <div className="small text-muted">
          <Icoon naam={s.icoon} kleur={s.kleur} /> {s.naam}
          {isNieuweSpot(spot.datum) && <Badge bg="info" text="dark" className="ms-2">Nieuw</Badge>}
          {(spot.versies ?? 0) > 1 && <Badge bg="secondary" className="ms-2">{spot.versies} versies</Badge>}
          {melding && <span role="status" className="ms-2">{melding}</span>}
        </div>
        {info?.overview && <div className="small text-muted spotlijst-omschrijving">{info.overview}</div>}
      </td>
      {kolommen.map((k) => <td key={k} className={celKlasse(k)}>{cel(k, spot, info)}</td>)}
      <td className="text-end text-nowrap">
        <SpotDownloadKnoppen spot={spot} info={info} video={video} meld={(tekst) => waarschuw(spot.titel, tekst)} />
        {sab && <Button size="sm" className="me-1" variant="success" disabled={bezig} title="Naar SABnzbd" onClick={() => void doe('sab')}>SAB</Button>}
        <PluginActieKnoppen messageId={spot.messageId} categorie={spot.categorie} className="me-1" variant="success" />
        <Button size="sm" className="me-1" variant="outline-primary" disabled={bezig} title="NZB-bestand downloaden" onClick={() => void doe('nzb')}>NZB</Button>
        <Button size="sm" variant={bewaard ? 'warning' : 'outline-secondary'} aria-pressed={bewaard} title={bewaard ? 'Niet meer bewaren' : 'Bewaren'} onClick={() => wisselBewaard(spot.messageId)}>★</Button>
        {spot.spotterId && <Button size="sm" className="ms-1" variant={favorieteSpotter ? 'warning' : 'outline-secondary'} aria-pressed={favorieteSpotter} title={favorieteSpotter ? 'Spotter niet meer volgen' : 'Spotter als favoriet markeren'} aria-label={`${favorieteSpotter ? 'Spotter niet meer volgen' : 'Spotter als favoriet markeren'}: ${spot.poster}`} onClick={() => { if (spot.spotterId) wisselSpotter(spot.spotterId) }}>☆</Button>}
      </td>
    </tr>
  )
}

type Props = { weergave: SpotWeergaveInstellingen; zetWeergave: (nieuw: SpotWeergaveInstellingen) => void; spots: Spot[]; info: Record<string, FilmInfo | null>; bewaard: Set<string>; favorieteSpotters: string[]; sab: boolean; wisselBewaard: (id: string) => void; wisselSpotter: (id: string) => void }

// Klikbare kolomkop: sorteert alle spots op de server; nog eens klikken keert de volgorde om.
const Kop = ({ veld, kolom, eerst = 'asc', rechts, children }: { kolom?: string; veld: string; eerst?: 'asc' | 'desc'; rechts?: boolean; children: string }) => {
  const [adres, zetAdres] = useSearchParams()
  const [nu, richting] = (adres.get('sorteer') ?? 'datum-desc').split('-')
  const actief = nu === veld
  const klik = () => {
    const nieuw = new URLSearchParams(adres)
    nieuw.set('sorteer', `${veld}-${actief ? (richting === 'asc' ? 'desc' : 'asc') : eerst}`)
    zetAdres(nieuw)
  }
  return (
    <th data-kolom={kolom} className={`${kolom ? 'kolom' : ''}${rechts ? ' text-end' : ''}`} title={kolom ? 'Sleep om te verplaatsen' : undefined} aria-sort={actief ? (richting === 'asc' ? 'ascending' : 'descending') : undefined}>
      <button type="button" className={`btn btn-link p-0 fw-bold text-nowrap text-decoration-none ${actief ? 'text-primary' : 'text-body'}`} title={`Sorteren op ${children.toLowerCase()}`} onClick={klik}>
        {children} <span aria-hidden="true" className={actief ? undefined : 'opacity-25'}>{actief ? (richting === 'asc' ? '▲' : '▼') : '↕'}</span>
      </button>
    </th>
  )
}

const SpotTabel = ({ spots, info, bewaard, favorieteSpotters, sab, wisselBewaard, wisselSpotter, weergave, zetWeergave }: Props) => {
  const velden = weergave.kaartvelden
  const gekozen = weergave.lijstkolommen ?? []
  const bewaardeVolgorde = weergave.kolomvolgorde ?? []
  const volgorde = [...bewaardeVolgorde.filter((k) => VOLGORDE.includes(k)), ...VOLGORDE.filter((k) => !bewaardeVolgorde.includes(k))]
  const kolommen = volgorde.filter((k) => (k in velden ? velden[k as keyof typeof velden] : gekozen.includes(k)))

  // Slepen aan een kolomkop; Sortable zet de kop terug, React tekent daarna de nieuwe volgorde.
  const kopregel = useRef<HTMLTableRowElement>(null)
  const laatste = useRef({ weergave, volgorde, zetWeergave })
  laatste.current = { weergave, volgorde, zetWeergave }
  useEffect(() => {
    if (!kopregel.current) return
    const sleep = Sortable.create(kopregel.current, {
      draggable: '.kolom',
      animation: 150,
      onEnd: ({ item, from, oldIndex, newIndex }) => {
        if (oldIndex === undefined || newIndex === undefined || oldIndex === newIndex) return
        const zichtbaar = [...from.querySelectorAll<HTMLElement>('.kolom')].map((th) => th.dataset.kolom!)
        from.removeChild(item)
        from.insertBefore(item, from.children[oldIndex] ?? null)
        const nu = laatste.current
        let i = 0
        // Verborgen kolommen houden hun plek.
        nu.zetWeergave({ ...nu.weergave, kolomvolgorde: nu.volgorde.map((k) => (zichtbaar.includes(k) ? zichtbaar[i++] : k)) })
      },
    })
    return () => sleep.destroy()
  }, [])

  const kop = (k: string) => {
    if (k === 'grootte') return <Kop key={k} kolom={k} veld="grootte" eerst="desc" rechts>Grootte</Kop>
    if (k === 'afzender') return <Kop key={k} kolom={k} veld="afzender">Spotter</Kop>
    if (k === 'datum') return <Kop key={k} kolom={k} veld="datum" eerst="desc">Datum</Kop>
    const naam = STANDAARDKOLOMMEN.find(([id]) => id === k)?.[1] ?? EXTRA.find((e) => e.id === k)?.naam
    return <th key={k} data-kolom={k} className={`kolom text-nowrap${k === 'reacties' ? ' text-end' : ''}`} title="Sleep om te verplaatsen" style={{ cursor: 'move' }}>{naam}</th>
  }
  return (
  <Card className="shadow-sm">
    <Table hover responsive className="spotlijst align-middle mb-0">
      <thead>
        <tr ref={kopregel}>
          <th><span className="visually-hidden">Afbeelding</span></th>
          <Kop veld="titel">Titel</Kop>
          {kolommen.map(kop)}
          <th className="text-end">
            <Dropdown autoClose="outside" align="end">
              <Dropdown.Toggle size="sm" variant="outline-secondary">Kolommen</Dropdown.Toggle>
              <Dropdown.Menu popperConfig={{ strategy: 'fixed' }} renderOnMount className="p-3 fw-normal text-start">
                {STANDAARDKOLOMMEN.map(([id, naam]) => <Form.Check key={id} type="switch" id={`kolom-${id}`} label={naam} checked={velden[id]} onChange={(e) => zetWeergave({ ...weergave, kaartvelden: { ...velden, [id]: e.target.checked } })} />)}
                <Dropdown.Divider />
                {EXTRA.map((k) => <Form.Check key={k.id} type="switch" id={`kolom-${k.id}`} label={k.naam} checked={gekozen.includes(k.id)} onChange={(e) => zetWeergave({ ...weergave, lijstkolommen: e.target.checked ? [...gekozen, k.id] : gekozen.filter((g) => g !== k.id) })} />)}
              </Dropdown.Menu>
            </Dropdown>
          </th>
        </tr>
      </thead>
      <tbody>
        {spots.map((spot) => <Rij key={spot.messageId} spot={spot} info={info[spot.messageId] ?? null} bewaard={bewaard.has(spot.messageId)} favorieteSpotter={spot.spotterId !== null && favorieteSpotters.includes(spot.spotterId)} sab={sab} wisselBewaard={wisselBewaard} wisselSpotter={wisselSpotter} kolommen={kolommen} />)}
      </tbody>
    </Table>
  </Card>
  )
}

export default SpotTabel
