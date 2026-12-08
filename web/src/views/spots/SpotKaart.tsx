import { useState, type CSSProperties } from 'react'
import { Link, useNavigate } from 'react-router'
import { Badge, Button, Card } from 'react-bootstrap'
import { api } from '@/api/client'
import type { FilmInfo, Spot } from './types'
import { datum, grootte, soort } from './soort'
import { useNzbActie } from './useNzbActie'
import { waarschuw } from './waarschuw'
import PluginActieKnoppen from '@/onderdelen/PluginActieKnoppen'
import SpotDownloadKnoppen from './SpotDownloadKnoppen'
import type { SpotWeergaveInstellingen } from '@/views/spots/filterState/weergaveInstellingen'
import { isNieuweSpot } from './spotNieuw'

const Icoon = ({ naam }: { naam: string }) => (
  <svg className="sa-icon kaart-icoon" aria-hidden="true">
    <use href={`/icons/sprite.svg#${naam}`}></use>
  </svg>
)

type Props = {
  spot: Spot
  info: FilmInfo | null
  bewaard: boolean
  favorieteSpotter: boolean
  sab: boolean
  wisselBewaard: (id: string) => void
  wisselSpotter: (id: string) => void
  velden: SpotWeergaveInstellingen['kaartvelden']
  verborgenKnoppen?: string[]
}

const SpotKaart = ({ spot, info, bewaard, favorieteSpotter, sab, wisselBewaard, wisselSpotter, velden, verborgenKnoppen }: Props) => {
  // De kaart volgt de verhouding van de afbeelding, zodat elke rij vol staat.
  const [verhouding, setVerhouding] = useState(0.7)
  const [geenBeeld, setGeenBeeld] = useState(false)
  const { naam, icoon, kleur } = soort(spot)
  const video = ['Films', 'Series', 'Erotiek'].includes(naam)
  const id = encodeURIComponent(spot.messageId)

  const { doe, bezig, melding } = useNzbActie(spot.messageId)

  const navigeer = useNavigate()
  const [openen, setOpenen] = useState(false)
  const speel = async () => {
    setOpenen(true)
    try {
      const nzb = await api.spotNzb(spot.messageId)
      const params = new URLSearchParams({ titel: info?.titel ?? spot.titel, spot: spot.messageId, naam: spot.titel })
      if (info?.jaar) params.set('jaar', String(info.jaar))
      void navigeer(`/afspelen/${encodeURIComponent(nzb.id)}?${params}`)
    } catch (e) {
      waarschuw(spot.titel, (e as Error).message)
      setOpenen(false)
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
          {isNieuweSpot(spot.datum) && <Badge bg="info" text="dark" title="Binnen de afgelopen 24 uur geplaatst">Nieuw</Badge>}
          {(spot.versies ?? 0) > 1 && <Badge bg="dark">{spot.versies} versies</Badge>}
          {velden.grootte && <Badge bg="dark" className="ms-auto">{grootte(spot.grootte)}</Badge>}
        </div>
        <div className="spotkaart-cijfers d-flex align-items-center gap-1 mt-2 mb-auto">
          {velden.reacties && (spot.reacties ?? 0) > 0 && <Badge bg="danger" pill title="Reacties"><Icoon naam="message-circle" /> {spot.reacties}</Badge>}
          {velden.imdb && info?.waardering ? <Badge bg="warning" text="dark" className="ms-auto" title="Waardering"><Icoon naam="star" /> {info.waardering.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}</Badge> : null}
        </div>
        {velden.datum && <small className="opacity-75">{datum(spot.datum)}</small>}
        <Card.Title as="h2" className="spotkaart-titel mb-1" title={spot.titel}>{spot.titel}</Card.Title>
        <div className="d-flex align-items-center gap-1 flex-wrap spotkaart-knoppen">
          <span className="text-truncate me-auto small">{velden.afzender && <><Icoon naam="user" /> {spot.poster}</>}</span>
          {velden.afzender && spot.spotterId && <Button size="sm" className="kaart-rond" variant={favorieteSpotter ? 'warning' : 'light'} aria-pressed={favorieteSpotter} title={favorieteSpotter ? 'Spotter niet meer volgen' : 'Spotter als favoriet markeren'} aria-label={`${favorieteSpotter ? 'Spotter niet meer volgen' : 'Spotter als favoriet markeren'}: ${spot.poster}`} onClick={() => { if (spot.spotterId) wisselSpotter(spot.spotterId) }}>★</Button>}
          {velden.ster && <Button size="sm" className="kaart-rond" variant={bewaard ? 'warning' : 'light'} aria-pressed={bewaard} title={bewaard ? 'Niet meer bewaren' : 'Bewaren'} onClick={() => wisselBewaard(spot.messageId)}><Icoon naam="star" /></Button>}
          {velden.speel && video && <Button size="sm" className="kaart-pil" variant="success" disabled={openen} title="Afspelen in de browser" onClick={() => void speel()}>▶ Speel</Button>}
          {velden.ddl && <SpotDownloadKnoppen kaart spot={spot} info={info} video={false} meld={(tekst) => waarschuw(spot.titel, tekst)} />}
          {sab && velden.sab && <Button size="sm" className="kaart-pil" variant="success" disabled={bezig} title="Naar SABnzbd" onClick={() => void doe('sab')}>SAB</Button>}
          <PluginActieKnoppen messageId={spot.messageId} categorie={spot.categorie} className="kaart-pil" variant="success" verborgen={verborgenKnoppen} />
          {velden.nzb && <Button size="sm" className="kaart-pil" variant="primary" disabled={bezig} title="NZB-bestand downloaden" onClick={() => void doe('nzb')}><Icoon naam="download" /> NZB</Button>}
        </div>
        {melding && <small role="status">{melding}</small>}
      </Card.ImgOverlay>
    </Card>
  )
}

export default SpotKaart
