import { useState, type CSSProperties } from 'react'
import { Link } from 'react-router'
import { Badge, Button, Card } from 'react-bootstrap'
import type { FilmInfo, Spot } from './types'

const grootte = (bytes: number) => (bytes >= 1024 ** 3 ? `${(bytes / 1024 ** 3).toFixed(2)} GB` : `${(bytes / 1024 ** 2).toFixed(1)} MB`)
const datum = (iso: string) => new Date(iso).toLocaleString('nl-NL', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })

const Icoon = ({ naam }: { naam: string }) => (
  <svg className="sa-icon kaart-icoon" aria-hidden="true">
    <use href={`/icons/sprite.svg#${naam}`}></use>
  </svg>
)

function soort(spot: Spot) {
  if (spot.categorie === 1) return { icoon: 'music', kleur: '#ec4899' }
  if (spot.categorie === 2) return { icoon: 'target', kleur: '#10b981' }
  if (spot.categorie === 3) return { icoon: 'monitor', kleur: '#0ea5e9' }
  if (spot.subCats.includes('z1')) return { icoon: 'tv', kleur: '#8b5cf6' }
  if (spot.subCats.includes('z2')) return { icoon: 'book-open', kleur: '#f59e0b' }
  if (spot.subCats.includes('z3')) return { icoon: 'eye-off', kleur: '#ef4444' }
  return { icoon: 'film', kleur: '#f97316' }
}

type Props = {
  spot: Spot
  info: FilmInfo | null
  bewaard: boolean
  sab: boolean
  wisselBewaard: (id: string) => void
}

const SpotKaart = ({ spot, info, bewaard, sab, wisselBewaard }: Props) => {
  // De kaart volgt de verhouding van de afbeelding, zodat elke rij vol staat.
  const [verhouding, setVerhouding] = useState(0.7)
  const [geenBeeld, setGeenBeeld] = useState(false)
  const [melding, setMelding] = useState('')
  const [bezig, setBezig] = useState(false)
  const { icoon, kleur } = soort(spot)
  const id = encodeURIComponent(spot.messageId)

  const haalNzb = async () => {
    const antwoord = await fetch(`/api/spots/${id}/nzb`, { method: 'POST' })
    if (!antwoord.ok) throw new Error('NZB ophalen mislukt')
    return ((await antwoord.json()) as { id: string }).id
  }
  const doe = async (actie: 'nzb' | 'sab') => {
    setBezig(true)
    setMelding('')
    try {
      const nzb = encodeURIComponent(await haalNzb())
      if (actie === 'nzb') window.location.href = `/api/nzb/${nzb}/bestand`
      else {
        const antwoord = await fetch(`/api/sabnzbd/nzb/${nzb}`, { method: 'POST' })
        if (!antwoord.ok) throw new Error('Sturen naar SABnzbd mislukt')
        setMelding('Naar SABnzbd gestuurd')
      }
    } catch (e) {
      setMelding((e as Error).message)
    } finally {
      setBezig(false)
    }
  }

  return (
    <Card className="spotkaart text-white" style={{ '--v': verhouding, '--kleur': kleur } as CSSProperties}>
      {geenBeeld ? (
        <div className="spotkaart-leeg" aria-hidden="true"><Icoon naam={icoon} /></div>
      ) : (
        <Card.Img
          src={`/api/spots/${id}/afbeelding?breedte=400`}
          alt=""
          loading="lazy"
          onLoad={(e) => {
            const { naturalWidth: b, naturalHeight: h } = e.currentTarget
            if (b && h) setVerhouding(Math.min(1.8, Math.max(0.65, b / h)))
          }}
          onError={() => setGeenBeeld(true)}
        />
      )}
      <Card.ImgOverlay className="d-flex flex-column p-2">
        <Link to={`/detail/${id}${spot.groep && (spot.versies ?? 0) > 1 ? `?groep=${encodeURIComponent(spot.groep)}` : ''}`} className="stretched-link" aria-label={`Open ${spot.titel}`} />
        <div className="d-flex align-items-start gap-1">
          <Badge bg="dark" aria-hidden="true"><Icoon naam={icoon} /></Badge>
          {(spot.versies ?? 0) > 1 && <Badge bg="dark">{spot.versies} versies</Badge>}
          <Badge bg="dark" className="ms-auto">{grootte(spot.grootte)}</Badge>
        </div>
        <div className="spotkaart-cijfers d-flex align-items-center gap-1 mt-2 mb-auto">
          {(spot.reacties ?? 0) > 0 && <Badge bg="danger" pill title="Reacties"><Icoon naam="message-circle" /> {spot.reacties}</Badge>}
          {info?.waardering ? <Badge bg="warning" text="dark" className="ms-auto" title="Waardering"><Icoon naam="star" /> {info.waardering.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}</Badge> : null}
        </div>
        <small className="opacity-75">{datum(spot.datum)}</small>
        <Card.Title as="h2" className="spotkaart-titel mb-1" title={spot.titel}>{spot.titel}</Card.Title>
        <div className="d-flex align-items-center gap-1 flex-wrap spotkaart-knoppen">
          <span className="text-truncate me-auto small"><Icoon naam="user" /> {spot.poster}</span>
          <Button size="sm" className="kaart-rond" variant={bewaard ? 'warning' : 'light'} aria-pressed={bewaard} title={bewaard ? 'Niet meer bewaren' : 'Bewaren'} onClick={() => wisselBewaard(spot.messageId)}><Icoon naam="star" /></Button>
          {sab && <Button size="sm" className="kaart-pil" variant="success" disabled={bezig} title="Naar SABnzbd" onClick={() => void doe('sab')}>SAB</Button>}
          <Button size="sm" className="kaart-pil" variant="primary" disabled={bezig} title="NZB-bestand downloaden" onClick={() => void doe('nzb')}><Icoon naam="download" /> NZB</Button>
        </div>
        {melding && <small role="status">{melding}</small>}
      </Card.ImgOverlay>
    </Card>
  )
}

export default SpotKaart
