import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Form, Table } from 'react-bootstrap'
import { haal, api } from '@/api/client'
import ComponentCard from '@/components/ComponentCard'

type Item = { nzbId: string; titel: string; pad: string; toegevoegd: string; automatisch: boolean }
const streamers = new Set(['jellystreamer', 'embystreamer', 'kodistreamer', 'plexstreamer'])
const pad = (id: string, route: string) => `/api/plugin/${encodeURIComponent(id)}/${route}`

export default function BibliotheekPlugins() {
  const cache = useQueryClient()
  const plugins = useQuery({ queryKey: ['plugins'], queryFn: api.plugins })
  const [gekozen, zetGekozen] = useState('')
  const beschikbaar = (plugins.data ?? []).filter(p => streamers.has(p.id.toLowerCase()))
  const id = beschikbaar.some(p => p.id === gekozen) ? gekozen : beschikbaar[0]?.id ?? ''
  const items = useQuery({ queryKey: ['streamer-items', id], queryFn: () => haal<Item[]>(pad(id, 'items')), enabled: Boolean(id), retry: false })
  const actie = useMutation({ mutationFn: (route: string) => haal<{ melding?: string }>(pad(id, route), { method: 'POST' }), onSettled: () => cache.invalidateQueries({ queryKey: ['streamer-items', id] }) })
  const verwijderen = useMutation({ mutationFn: (itemId: string) => haal<void>(pad(id, `items/${encodeURIComponent(itemId)}`), { method: 'DELETE' }), onSettled: () => cache.invalidateQueries({ queryKey: ['streamer-items', id] }) })
  return <main className="content-wrapper"><ComponentCard title={<h2>Bibliotheek <span className="fw-300"><i>Streamerplugins</i></span></h2>} toolbox zonderSluiten>
    <div className="panel-content">
      <p>Kies een streamerplugin om de items te bekijken en te beheren. Elk plugin houdt zijn eigen bibliotheek bij.</p>
      {!beschikbaar.length && <Alert variant="info">Installeer en start eerst JellyStreamer, EmbyStreamer, KodiStreamer of PlexStreamer.</Alert>}
      {beschikbaar.length > 0 && <Form.Select className="mb-3" aria-label="Streamerplugin" value={id} onChange={e => zetGekozen(e.target.value)}>{beschikbaar.map(p => <option key={p.id} value={p.id}>{p.naam}</option>)}</Form.Select>}
      {items.isPending && <p role="status">Bibliotheek laden…</p>}
      {items.isError && <Alert variant="warning">{items.error.message || 'De pluginbibliotheek kon niet worden geladen.'}</Alert>}
      {actie.isError && <Alert variant="danger">{actie.error.message}</Alert>}
      {verwijderen.isError && <Alert variant="danger">{verwijderen.error.message}</Alert>}
      {items.data && <>
        <div className="d-flex gap-2 mb-3"><Button disabled={actie.isPending} onClick={() => actie.mutate('herstellen')}>Streamadressen herstellen</Button><Button variant="outline-secondary" disabled={actie.isPending} onClick={() => actie.mutate('test')}>Verbinding testen</Button></div>
        {!items.data.length ? <p>Deze pluginbibliotheek is nog leeg.</p> : <Table responsive striped hover><thead><tr><th>Titel</th><th>Pad</th><th>Toegevoegd</th><th>Type</th><th></th></tr></thead><tbody>{items.data.map(item => <tr key={item.nzbId}><td>{item.titel}</td><td className="text-break">{item.pad}</td><td>{new Date(item.toegevoegd).toLocaleString('nl-NL')}</td><td>{item.automatisch ? 'Automatisch' : 'Zelf toegevoegd'}</td><td><Button size="sm" variant="outline-danger" disabled={verwijderen.isPending} onClick={() => verwijderen.mutate(item.nzbId)}>Verwijderen</Button></td></tr>)}</tbody></Table>}
      </>}
    </div>
  </ComponentCard></main>
}
