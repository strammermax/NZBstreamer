// TMDB-treffers met de knop "Op wensenlijst"; ook onder de zoekresultaten van de spots.
import { useState } from 'react'
import { Link } from 'react-router'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Badge, Button, Card, ListGroup } from 'react-bootstrap'
import { ApiFout, haal } from '@/api/client'

export const WENSEN = '/api/plugin/wensenlijst'
export type Treffer = { tmdbId: number; soort: 'film' | 'serie'; titel: string; jaar: number | null; poster: string | null; omschrijving: string; releaseDatum: string | null; wensId: number | null; spot: string | null }

export const wensToevoegen = (wens: { titel: string; soort: string; jaar?: number | null; tmdbId?: number; poster?: string | null }) =>
  haal<unknown>(`${WENSEN}/wensen`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(wens) })

// stil: onder de spots alleen iets tonen als er treffers zijn; leeg: er zijn geen spots, dan altijd uitleg of een knop.
const Treffers = ({ tekst, soort = '', stil, leeg }: { tekst: string; soort?: string; stil?: boolean; leeg?: boolean }) => {
  const [gezet, setGezet] = useState('')
  const cache = useQueryClient()
  const [fout, setFout] = useState('')
  const [bezig, setBezig] = useState(0)
  const q = useQuery({
    queryKey: ['wens-zoeken', tekst, soort],
    queryFn: () => haal<{ treffers: Treffer[] }>(`${WENSEN}/zoeken?${new URLSearchParams({ tekst, soort })}`),
    enabled: tekst.trim().length > 1, retry: false,
  })
  const voegToe = async (t: Treffer) => {
    setBezig(t.tmdbId)
    setFout('')
    try {
      await wensToevoegen({ titel: t.titel, soort: t.soort, jaar: t.jaar, tmdbId: t.tmdbId, poster: t.poster })
      await Promise.all([cache.invalidateQueries({ queryKey: ['wensen'] }), q.refetch()])
    } catch (e) {
      setFout((e as Error).message)
    } finally {
      setBezig(0)
    }
  }
  const treffers = q.data?.treffers ?? []
  const zoZetten = async () => {
    setFout('')
    try {
      await wensToevoegen({ titel: tekst, soort: soort || 'film' })
      setGezet(tekst)
      await cache.invalidateQueries({ queryKey: ['wensen'] })
    } catch (e) {
      setFout((e as Error).message)
    }
  }
  const geenPlugin = q.error instanceof ApiFout && (q.error.status === 404 || q.error.status === 503)
  if (stil && !treffers.length) {
    if (!leeg || q.isLoading) return null
    return (
      <Card body className="mt-3">
        <div className="d-flex flex-wrap align-items-center gap-2">
          <span className="me-auto">
            <strong>Staat “{tekst}” er nog niet?</strong>{' '}
            {geenPlugin ? <>Met de plugin Wensenlijst krijg je een melding zodra hij verschijnt. <Link to="/plugins">Naar Plugins</Link></>
              : q.isError ? q.error.message : 'Zet hem op je wensenlijst, dan krijg je een melding.'}
          </span>
          {!geenPlugin && <Button size="sm" disabled={gezet === tekst} onClick={() => void zoZetten()}>{gezet === tekst ? 'Staat op de lijst' : 'Op wensenlijst'}</Button>}
        </div>
        {fout && <div className="text-danger small mt-1">{fout}</div>}
      </Card>
    )
  }
  if (q.isLoading) return <p role="status">Zoeken bij TMDB…</p>
  if (q.isError) return <Alert variant="warning">{q.error instanceof ApiFout && (q.error.status === 404 || q.error.status === 503) ? 'De plugin Wensenlijst is niet geïnstalleerd.' : q.error.message}</Alert>
  if (q.data && !treffers.length) return <Card body>Niets gevonden bij TMDB.</Card>
  return (
    <>
      {stil && <h2 className="h5 mt-4">Niet gevonden wat je zocht?</h2>}
      {fout && <Alert variant="danger">{fout}</Alert>}
      <ListGroup>
        {treffers.map((t) => (
          <ListGroup.Item key={`${t.soort}-${t.tmdbId}`} className="d-flex align-items-start gap-3">
            <Link to={`/titel/${t.soort}/${t.tmdbId}`} aria-label={t.titel}>
              {t.poster ? <img src={t.poster} alt="" width={60} loading="lazy" referrerPolicy="no-referrer" className="rounded" /> : <span className="d-inline-block" style={{ width: 60 }} />}
            </Link>
            <div className="flex-grow-1">
              <div className="fw-bold"><Link to={`/titel/${t.soort}/${t.tmdbId}`}>{t.titel}{t.jaar ? ` (${t.jaar})` : ''}</Link> <Badge bg="secondary">{t.soort === 'serie' ? 'Serie' : 'Film'}</Badge></div>
              <div className="small">{t.omschrijving}</div>
              {t.releaseDatum && <div className="small text-muted">Verschijnt: {new Date(t.releaseDatum).toLocaleDateString('nl-NL')}</div>}
              {t.spot && <Link className="small" to={`/detail/${encodeURIComponent(t.spot)}`}>Staat al in de spots</Link>}
            </div>
            <Button size="sm" className="text-nowrap" variant={t.wensId ? 'outline-secondary' : 'primary'} disabled={Boolean(t.wensId) || bezig === t.tmdbId} onClick={() => void voegToe(t)}>
              {t.wensId ? 'Staat op de lijst' : 'Op wensenlijst'}
            </Button>
          </ListGroup.Item>
        ))}
      </ListGroup>
    </>
  )
}

export default Treffers
