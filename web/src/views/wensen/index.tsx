// De wensenlijst: wat er nog niet is en waarvoor je een melding wilt.
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Badge, Button, Card, Form, ListGroup } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'
import { ApiFout, haal } from '@/api/client'
import Treffers, { WENSEN, wensToevoegen } from './Treffers'
import TmdbSleutel from './TmdbSleutel'

type Wens = { id: number; titel: string; jaar: number | null; soort: 'film' | 'serie'; tmdbId: number | null; poster: string | null; minResolutie: number | null; status: 'gezocht' | 'gevonden'; spot: string | null; toegevoegd: string }

const WensenPagina = () => {
  const cache = useQueryClient()
  const [tekst, setTekst] = useState('')
  const [gezocht, setGezocht] = useState('')
  const [soort, setSoort] = useState('')
  const [fout, setFout] = useState('')
  const q = useQuery({ queryKey: ['wensen'], queryFn: () => haal<Wens[]>(`${WENSEN}/wensen`), retry: false })
  const ververs = () => Promise.all([cache.invalidateQueries({ queryKey: ['wensen'] }), cache.invalidateQueries({ queryKey: ['wens-zoeken'] })])
  const doe = (werk: Promise<unknown>) => { setFout(''); werk.then(ververs).catch((e: Error) => setFout(e.message)) }
  const zoek = (e: FormEvent) => { e.preventDefault(); setGezocht(tekst.trim()) }
  const ontbreekt = q.error instanceof ApiFout && (q.error.status === 404 || q.error.status === 503)

  return (
    <div className="content-wrapper">
      <PageMeta title="Wensenlijst" />
      <h1 className="subheader-title">Wensenlijst</h1>
      <TmdbSleutel />
      {ontbreekt ? (
        <Alert variant="info">De plugin Wensenlijst is niet geïnstalleerd of draait niet. <Link to="/plugins">Naar Plugins</Link></Alert>
      ) : (
        <>
          <Form className="d-flex flex-wrap gap-2 mb-3" onSubmit={zoek}>
            <Form.Control className="flex-grow-1 w-auto" type="search" placeholder="Film of serie die je wilt…" aria-label="Titel" value={tekst} onChange={(e) => setTekst(e.target.value)} />
            <Form.Select className="w-auto" aria-label="Soort" value={soort} onChange={(e) => setSoort(e.target.value)}>
              <option value="">Films en series</option><option value="film">Films</option><option value="serie">Series</option>
            </Form.Select>
            <Button type="submit" disabled={tekst.trim().length < 2}>Zoeken</Button>
            {/* zonder TMDB-sleutel kan de titel ook zo op de lijst */}
            <Button variant="outline-primary" disabled={tekst.trim().length < 2} onClick={() => doe(wensToevoegen({ titel: tekst.trim(), soort: soort || 'film' }))}>Zo toevoegen</Button>
          </Form>
          {fout && <Alert variant="danger">{fout}</Alert>}
          {gezocht && <div className="mb-4"><Treffers tekst={gezocht} soort={soort} /></div>}

          <h2 className="h5">Op je lijst</h2>
          {q.isError && <Alert variant="danger">{q.error.message}</Alert>}
          {q.data && !q.data.length && <Card body>Je wensenlijst is nog leeg.</Card>}
          <ListGroup>
            {(q.data ?? []).map((w) => (
              <ListGroup.Item key={w.id} className="d-flex align-items-center gap-3">
                {w.poster ? <img src={w.poster} alt="" width={40} referrerPolicy="no-referrer" className="rounded" /> : <span style={{ width: 40 }} />}
                <div className="flex-grow-1">
                  <div className="fw-bold">{w.titel}{w.jaar ? ` (${w.jaar})` : ''} <Badge bg="secondary">{w.soort === 'serie' ? 'Serie' : 'Film'}</Badge></div>
                  <div className="small text-muted">Toegevoegd {new Date(w.toegevoegd).toLocaleDateString('nl-NL')}</div>
                </div>
                {w.status === 'gevonden' && w.spot ? <Link className="btn btn-sm btn-success" to={`/detail/${encodeURIComponent(w.spot)}`}>Gevonden</Link> : <Badge bg={w.status === 'gevonden' ? 'success' : 'warning'} text={w.status === 'gevonden' ? undefined : 'dark'}>{w.status}</Badge>}
                <Button size="sm" variant="outline-danger" onClick={() => { if (window.confirm(`“${w.titel}” van de wensenlijst halen?`)) doe(haal<void>(`${WENSEN}/wensen/${w.id}`, { method: 'DELETE' })) }}>Verwijderen</Button>
              </ListGroup.Item>
            ))}
          </ListGroup>
        </>
      )}
    </div>
  )
}

export default WensenPagina
