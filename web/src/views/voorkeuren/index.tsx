import { useEffect, useState } from 'react'
import { Alert, Button, Card, Form, Spinner } from 'react-bootstrap'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Navigate } from 'react-router'
import PageMeta from '@/components/PageMeta'
import { haal } from '@/api/client'
import type { PluginGebruikersVoorkeuren } from '@/api/typen'
import { useAanmelding } from '@/onderdelen/aanmelding'

type Waarden = Record<string, unknown>

const Voorkeuren = () => {
  const aanmelding = useAanmelding().data
  const cache = useQueryClient()
  const query = useQuery({
    queryKey: ['mijn-pluginvoorkeuren'],
    queryFn: () => haal<PluginGebruikersVoorkeuren[]>('/api/ik/plugins'),
    enabled: aanmelding?.accountsAan === true && aanmelding.aangemeld,
    retry: false,
  })
  const [concept, setConcept] = useState<Record<string, Waarden>>({})
  const [melding, setMelding] = useState('')
  const [opgeslagen, setOpgeslagen] = useState('')

  useEffect(() => {
    if (query.data) setConcept(Object.fromEntries(query.data.map((p) => [p.id, p.waarden])))
  }, [query.data])

  if (aanmelding?.accountsAan && !aanmelding.aangemeld) return <Navigate to="/auth/login" replace />
  if (aanmelding?.accountsAan === false) return <div className="content-wrapper"><Alert variant="info">Persoonlijke pluginvoorkeuren zijn beschikbaar wanneer gebruikersaccounts zijn ingeschakeld.</Alert></div>

  const wijzig = (id: string, sleutel: string, waarde: unknown) => setConcept((huidig) => ({
    ...huidig,
    [id]: { ...(huidig[id] ?? {}), [sleutel]: waarde },
  }))

  const bewaar = async (plugin: PluginGebruikersVoorkeuren) => {
    setMelding('')
    setOpgeslagen('')
    try {
      await haal<void>(`/api/ik/plugins/${encodeURIComponent(plugin.id)}/voorkeuren`, {
        method: 'PUT', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ waarden: concept[plugin.id] ?? {} }),
      })
      await cache.invalidateQueries({ queryKey: ['mijn-pluginvoorkeuren'] })
      await cache.invalidateQueries({ queryKey: ['mijn-pluginvoorkeur'] })
      setOpgeslagen(plugin.id)
    } catch (e) {
      setMelding((e as Error).message)
    }
  }

  return (
    <div className="content-wrapper">
      <PageMeta title="Mijn pluginvoorkeuren" />
      <h1 className="subheader-title mb-2">Mijn pluginvoorkeuren</h1>
      <p className="text-muted">Deze keuzes gelden alleen voor jouw account. Serverinstellingen beheert een administrator.</p>
      {melding && <Alert variant="danger">{melding}</Alert>}
      {query.isPending && <Spinner animation="border" role="status" />}
      {query.isError && <Alert variant="danger">Pluginvoorkeuren konden niet worden geladen.</Alert>}
      {query.data?.length === 0 && <Card body>Er zijn nog geen persoonlijke plugininstellingen beschikbaar.</Card>}
      {query.data?.map((plugin) => (
        <Card key={plugin.id} className="mb-3">
          <Card.Header>{plugin.naam}</Card.Header>
          <Card.Body>
            {plugin.instellingen.map((instelling) => {
              const waarde = concept[plugin.id]?.[instelling.sleutel] ?? instelling.standaard ?? ''
              if (instelling.soort === 'aan') return <Form.Check key={instelling.sleutel} type="switch" className="mb-3" label={instelling.label} checked={Boolean(waarde)} onChange={(e) => wijzig(plugin.id, instelling.sleutel, e.target.checked)} />
              if (instelling.soort === 'keuze') return <Form.Group key={instelling.sleutel} className="mb-3"><Form.Label>{instelling.label}</Form.Label><Form.Select value={String(waarde)} onChange={(e) => wijzig(plugin.id, instelling.sleutel, e.target.value)}>{(instelling.keuzes ?? []).map((keuze) => <option key={keuze}>{keuze}</option>)}</Form.Select></Form.Group>
              if (instelling.soort === 'getal') return <Form.Group key={instelling.sleutel} className="mb-3"><Form.Label>{instelling.label}</Form.Label><Form.Control type="number" min={instelling.min ?? undefined} max={instelling.max ?? undefined} value={String(waarde)} onChange={(e) => wijzig(plugin.id, instelling.sleutel, e.target.value === '' ? null : Number(e.target.value))} /></Form.Group>
              return <Form.Group key={instelling.sleutel} className="mb-3"><Form.Label>{instelling.label}</Form.Label><Form.Control value={String(waarde)} onChange={(e) => wijzig(plugin.id, instelling.sleutel, e.target.value)} /></Form.Group>
            })}
            {plugin.instellingen.some((i) => i.uitleg) && <div className="small text-muted mb-3">{plugin.instellingen.filter((i) => i.uitleg).map((i) => i.uitleg).join(' ')}</div>}
            <Button onClick={() => void bewaar(plugin)}>{opgeslagen === plugin.id ? 'Opgeslagen' : 'Opslaan'}</Button>
          </Card.Body>
        </Card>
      ))}
    </div>
  )
}

export default Voorkeuren
