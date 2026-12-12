import { useEffect, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert } from 'react-bootstrap'
import { haal } from '@/api/client'

type Status = { aan: boolean; url: string; indexNaam: string; sleutelIngesteld: boolean; status: string }

export default function MeilisearchForm() {
  const cache = useQueryClient()
  const q = useQuery({ queryKey: ['instellingen', 'meilisearch'], queryFn: () => haal<Status>('/api/instellingen/meilisearch'), retry: false })
  const [aan, setAan] = useState(false)
  const [url, setUrl] = useState('')
  const [indexNaam, setIndexNaam] = useState('nzbstreamer')
  const [apiSleutel, setApiSleutel] = useState('')
  const [sleutelWissen, setSleutelWissen] = useState(false)
  const [melding, setMelding] = useState('')
  useEffect(() => {
    if (!q.data) return
    setAan(q.data.aan); setUrl(q.data.url); setIndexNaam(q.data.indexNaam)
  }, [q.data])
  const opslaan = useMutation({
    mutationFn: () => haal<Status>('/api/instellingen/meilisearch', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ aan, url, indexNaam, apiSleutel: apiSleutel || null, sleutelWissen }) }),
    onSuccess: async status => { setApiSleutel(''); setSleutelWissen(false); cache.setQueryData(['instellingen', 'meilisearch'], status); await cache.invalidateQueries({ queryKey: ['instellingen', 'meilisearch'] }); setMelding(status.status) },
    onError: e => setMelding(e instanceof Error ? e.message : 'Meilisearch-instellingen opslaan is mislukt.'),
  })
  const verzend = (e: FormEvent) => { e.preventDefault(); setMelding(''); opslaan.mutate() }
  if (q.isPending) return <p role="status">Meilisearch-instellingen laden…</p>
  if (q.isError && !q.data) return <Alert variant="danger">Meilisearch-instellingen konden niet worden geladen.</Alert>
  return <form onSubmit={verzend} className="d-grid gap-3" style={{ maxWidth: '42rem' }}>
    <p>Meilisearch is optioneel. Nieuwe spots worden in batches bijgewerkt; een volledige herindexering bouwt een tijdelijke index op en wisselt die daarna in één stap om. De omgevingsvariabelen <code>MEILI_URL</code> en <code>MEILI_MASTER_KEY</code> overschrijven de URL en sleutel; een ingestelde <code>MEILI_URL</code> schakelt Meilisearch in.</p>
    <label className="form-check"><input className="form-check-input" type="checkbox" checked={aan} onChange={e => setAan(e.target.checked)} /> <span className="form-check-label">Meilisearch gebruiken</span></label>
    <label>Server-URL<input className="form-control" type="url" placeholder="http://meilisearch:7700" value={url} onChange={e => setUrl(e.target.value)} /></label>
    <label>Indexnaam<input className="form-control" value={indexNaam} onChange={e => setIndexNaam(e.target.value)} /></label>
    <label>API-sleutel{q.data?.sleutelIngesteld && <span className="small text-muted"> (ingesteld; leeg laten om te behouden)</span>}<input className="form-control" type="password" autoComplete="new-password" value={apiSleutel} onChange={e => setApiSleutel(e.target.value)} /></label>
    {q.data?.sleutelIngesteld && <label className="form-check"><input className="form-check-input" type="checkbox" checked={sleutelWissen} onChange={e => setSleutelWissen(e.target.checked)} /> <span className="form-check-label">Opgeslagen API-sleutel wissen</span></label>}
    {melding && <Alert variant={opslaan.isError ? 'danger' : 'info'} role="status">{melding}</Alert>}
    <div><button className="btn btn-primary" type="submit" disabled={opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan en indexeren'}</button></div>
  </form>
}
