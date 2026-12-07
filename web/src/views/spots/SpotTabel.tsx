// De lijstweergave van het overzicht: één regel per spot, met dezelfde knoppen als de kaart.
import { Link, useSearchParams } from 'react-router'
import { Badge, Button, Card, Table } from 'react-bootstrap'
import type { SpotWeergaveInstellingen } from '@/schermen/posters/weergaveInstellingen'
import { datum, grootte, soort } from './soort'
import type { FilmInfo, Spot } from './types'
import { useNzbActie } from './useNzbActie'
import SpotDownloadKnoppen from './SpotDownloadKnoppen'
import { useState } from 'react'

type RijProps = { spot: Spot; info: FilmInfo | null; bewaard: boolean; sab: boolean; wisselBewaard: (id: string) => void; velden: SpotWeergaveInstellingen['kaartvelden'] }

const Icoon = ({ naam, kleur }: { naam: string; kleur?: string }) => (
  <svg className="sa-icon kaart-icoon" style={kleur ? { color: kleur, stroke: kleur } : undefined} aria-hidden="true"><use href={`/icons/sprite.svg#${naam}`}></use></svg>
)

const Rij = ({ spot, info, bewaard, sab, wisselBewaard, velden }: RijProps) => {
  const { doe, bezig, melding } = useNzbActie(spot.messageId)
  const s = soort(spot)
  const [fout, setFout] = useState('')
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
          {(spot.versies ?? 0) > 1 && <Badge bg="secondary" className="ms-2">{spot.versies} versies</Badge>}
          {melding && <span role="status" className="ms-2">{melding}</span>}
          {fout && <span role="alert" className="ms-2 text-danger">{fout}</span>}
        </div>
      </td>
      {velden.imdb && <td className="text-nowrap">{info?.waardering ? <Badge bg="warning" text="dark">★ {info.waardering.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}</Badge> : null}</td>}
      {velden.reacties && <td className="text-end">{spot.reacties || ''}</td>}
      {velden.grootte && <td className="text-end text-nowrap">{grootte(spot.grootte)}</td>}
      {velden.afzender && <td className="text-break">{spot.poster}</td>}
      {velden.datum && <td className="text-nowrap">{datum(spot.datum)}</td>}
      <td className="text-end text-nowrap">
        <Button size="sm" className="me-1" variant={bewaard ? 'warning' : 'outline-secondary'} aria-pressed={bewaard} title={bewaard ? 'Niet meer bewaren' : 'Bewaren'} onClick={() => wisselBewaard(spot.messageId)}>★</Button>
        {video && <SpotDownloadKnoppen spot={spot} info={info} meld={setFout} />}
        {sab && <Button size="sm" className="me-1" variant="success" disabled={bezig} title="Naar SABnzbd" onClick={() => void doe('sab')}>SAB</Button>}
        <Button size="sm" variant="outline-primary" disabled={bezig} title="NZB-bestand downloaden" onClick={() => void doe('nzb')}>NZB</Button>
      </td>
    </tr>
  )
}

type Props = { spots: Spot[]; info: Record<string, FilmInfo | null>; bewaard: Set<string>; sab: boolean; wisselBewaard: (id: string) => void; velden: SpotWeergaveInstellingen['kaartvelden'] }

// Klikbare kolomkop: sorteert alle spots op de server; nog eens klikken keert de volgorde om.
const Kop = ({ veld, eerst = 'asc', rechts, children }: { veld: string; eerst?: 'asc' | 'desc'; rechts?: boolean; children: string }) => {
  const [adres, zetAdres] = useSearchParams()
  const [nu, richting] = (adres.get('sorteer') ?? 'datum-desc').split('-')
  const actief = nu === veld
  const klik = () => {
    const nieuw = new URLSearchParams(adres)
    nieuw.set('sorteer', `${veld}-${actief ? (richting === 'asc' ? 'desc' : 'asc') : eerst}`)
    zetAdres(nieuw)
  }
  return (
    <th className={rechts ? 'text-end' : undefined} aria-sort={actief ? (richting === 'asc' ? 'ascending' : 'descending') : undefined}>
      <button type="button" className={`btn btn-link p-0 fw-bold text-nowrap text-decoration-none ${actief ? 'text-primary' : 'text-body'}`} title={`Sorteren op ${children.toLowerCase()}`} onClick={klik}>
        {children} <span aria-hidden="true" className={actief ? undefined : 'opacity-25'}>{actief ? (richting === 'asc' ? '▲' : '▼') : '↕'}</span>
      </button>
    </th>
  )
}

const SpotTabel = ({ spots, info, bewaard, sab, wisselBewaard, velden }: Props) => (
  <Card className="shadow-sm">
    <Table hover responsive className="spotlijst align-middle mb-0">
      <thead>
        <tr>
          <th><span className="visually-hidden">Afbeelding</span></th>
          <Kop veld="titel">Titel</Kop>
          {velden.imdb && <th>Cijfer</th>}
          {velden.reacties && <th className="text-end">Reacties</th>}
          {velden.grootte && <Kop veld="grootte" eerst="desc" rechts>Grootte</Kop>}
          {velden.afzender && <Kop veld="afzender">Spotter</Kop>}
          {velden.datum && <Kop veld="datum" eerst="desc">Datum</Kop>}
          <th><span className="visually-hidden">Acties</span></th>
        </tr>
      </thead>
      <tbody>
        {spots.map((spot) => <Rij key={spot.messageId} spot={spot} info={info[spot.messageId] ?? null} bewaard={bewaard.has(spot.messageId)} sab={sab} wisselBewaard={wisselBewaard} velden={velden} />)}
      </tbody>
    </Table>
  </Card>
)

export default SpotTabel
