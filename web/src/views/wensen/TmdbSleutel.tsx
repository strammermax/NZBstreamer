// De TMDB-sleutel direct bij de wensenlijst. Het is dezelfde serverinstelling als bij Instellingen → Posters (TMDB);
// de sleutel gaat alleen naar de server en komt nooit terug.
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Card, Form } from 'react-bootstrap'
import { api } from '@/api/client'

const TmdbSleutel = () => {
  const cache = useQueryClient()
  // Alleen beheerders mogen dit lezen; anderen zien niets.
  const q = useQuery({ queryKey: ['instellingen', 'metadata'], queryFn: api.metadataInstellingen, retry: false })
  const [sleutel, setSleutel] = useState('')
  const [open, setOpen] = useState(false)
  const [cijfers, setCijfers] = useState('')
  const [bezig, setBezig] = useState(false)
  const [uitslag, setUitslag] = useState<{ goed: boolean; tekst: string } | null>(null)
  if (!q.data) return null
  const ingesteld = q.data.sleutelIngesteld

  const opslaan = async (e: FormEvent) => {
    e.preventDefault()
    setBezig(true)
    setUitslag(null)
    try {
      await api.metadataInstellingenOpslaan({ aan: true, taal: q.data.taal, sleutel: sleutel.trim() })
      setSleutel('')
      setUitslag({ goed: true, tekst: (await api.metadataTesten()).melding })
      setOpen(false)
      await Promise.all([q.refetch(), cache.invalidateQueries({ queryKey: ['wens-zoeken'] })])
    } catch (fout) {
      setUitslag({ goed: false, tekst: (fout as Error).message })
    } finally {
      setBezig(false)
    }
  }

  const cijfersOpslaan = async (e: FormEvent) => {
    e.preventDefault()
    setUitslag(null)
    try {
      await api.metadataInstellingenOpslaan({ aan: q.data.aan, taal: q.data.taal, cijferSleutel: cijfers.trim() })
      setCijfers('')
      setUitslag({ goed: true, tekst: 'Sleutel voor de cijfers opgeslagen.' })
      await q.refetch()
    } catch (fout) {
      setUitslag({ goed: false, tekst: (fout as Error).message })
    }
  }

  return (
    <div className="mb-3">
      {ingesteld && !open ? (
        <div className="small text-muted">TMDB-sleutel is ingesteld. <Button variant="link" size="sm" className="p-0 align-baseline" onClick={() => setOpen(true)}>Wijzigen</Button></div>
      ) : (
        <Card body>
          <Form onSubmit={(e) => void opslaan(e)}>
            <Form.Label htmlFor="wens-tmdb" className="fw-bold">TMDB-sleutel</Form.Label>
            <p className="small text-muted mb-2">Nodig om films en series te zoeken. Gratis aan te vragen bij themoviedb.org. Zelfde instelling als <Link to="/instellingen?tab=posters">Posters (TMDB)</Link>.</p>
            <div className="d-flex flex-wrap gap-2">
              <Form.Control id="wens-tmdb" className="flex-grow-1 w-auto" type="password" autoComplete="new-password" placeholder="API-sleutel of Read Access Token" value={sleutel} onChange={(e) => setSleutel(e.target.value)} />
              <Button type="submit" disabled={!sleutel.trim() || bezig}>{bezig ? 'Controleren…' : 'Opslaan en testen'}</Button>
              {ingesteld && <Button variant="outline-secondary" onClick={() => setOpen(false)}>Annuleren</Button>}
            </div>
          </Form>
        </Card>
      )}
      {/* pas tonen als de server dit kent */}
      {q.data.cijferSleutelIngesteld !== undefined && (
        <Form className="d-flex flex-wrap gap-2 mt-2" onSubmit={(e) => void cijfersOpslaan(e)}>
          <Form.Control className="flex-grow-1 w-auto" type="password" autoComplete="new-password" aria-label="MDBList-sleutel" placeholder={q.data.cijferSleutelIngesteld ? 'MDBList-sleutel is ingesteld; typ om te wijzigen' : 'MDBList-sleutel (voor IMDb en Rotten Tomatoes)'} value={cijfers} onChange={(e) => setCijfers(e.target.value)} />
          <Button type="submit" disabled={!cijfers.trim()}>Opslaan</Button>
        </Form>
      )}
      {uitslag && <Alert variant={uitslag.goed ? 'success' : 'danger'} className="py-2 mt-2 mb-0">{uitslag.tekst}</Alert>}
    </div>
  )
}

export default TmdbSleutel
