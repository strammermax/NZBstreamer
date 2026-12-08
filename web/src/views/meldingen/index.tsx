// Alle meldingen: filteren, zoeken, gelezen maken en opruimen.
import { useState } from 'react'
import { Link } from 'react-router'
import { Alert, Badge, Button, Card, Form, ListGroup } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'
import { ApiFout } from '@/api/client'
import { ERNST, SOORTEN, useMeldingActies, useMeldingen } from '@/onderdelen/meldingen'

const PER_PAGINA = 25

const MeldingenPagina = () => {
  const [soort, setSoort] = useState('')
  const [gelezen, setGelezen] = useState('')
  const [zoek, setZoek] = useState('')
  const [pagina, setPagina] = useState(1)
  const [gekozen, setGekozen] = useState<number[]>([])
  const [fout, setFout] = useState('')
  const vraag = new URLSearchParams({ pagina: String(pagina), perPagina: String(PER_PAGINA) })
  if (soort) vraag.set('soort', soort)
  if (gelezen) vraag.set('gelezen', gelezen)
  if (zoek.trim()) vraag.set('zoek', zoek.trim())
  const q = useMeldingen(String(vraag))
  const acties = useMeldingActies()
  const meldingen = q.data?.meldingen ?? []
  const paginas = Math.max(1, Math.ceil((q.data?.totaal ?? 0) / PER_PAGINA))
  const filter = (zet: (v: string) => void) => (v: string) => { zet(v); setPagina(1); setGekozen([]) }
  const doe = (werk: Promise<void>) => { setFout(''); werk.then(() => setGekozen([])).catch((e: Error) => setFout(e.message)) }
  const nietBeschikbaar = q.error instanceof ApiFout && q.error.status === 404

  return (
    <div className="content-wrapper">
      <PageMeta title="Meldingen" />
      <div className="d-flex flex-wrap align-items-center gap-2 mb-3">
        <h1 className="subheader-title mb-0 me-auto">Meldingen</h1>
        <Button size="sm" variant="outline-primary" disabled={!q.data?.ongelezen} onClick={() => doe(acties.allesGelezen())}>Alles gelezen</Button>
        <Button size="sm" variant="outline-danger" onClick={() => { if (window.confirm('Alle gelezen meldingen wissen?')) doe(acties.wisGelezen()) }}>Gelezen wissen</Button>
      </div>
      <div className="d-flex flex-wrap gap-2 mb-3">
        <Form.Select size="sm" className="w-auto" aria-label="Soort" value={soort} onChange={(e) => filter(setSoort)(e.target.value)}>
          <option value="">Alle soorten</option>
          {Object.entries(SOORTEN).map(([id, naam]) => <option key={id} value={id}>{naam}{q.data?.perSoort[id] ? ` (${q.data.perSoort[id]})` : ''}</option>)}
        </Form.Select>
        <Form.Select size="sm" className="w-auto" aria-label="Gelezen of ongelezen" value={gelezen} onChange={(e) => filter(setGelezen)(e.target.value)}>
          <option value="">Gelezen en ongelezen</option><option value="false">Ongelezen</option><option value="true">Gelezen</option>
        </Form.Select>
        <Form.Control size="sm" className="w-auto" type="search" placeholder="Zoeken…" aria-label="Zoeken in meldingen" value={zoek} onChange={(e) => filter(setZoek)(e.target.value)} />
        {gekozen.length > 0 && <>
          <Button size="sm" onClick={() => doe(acties.markeer(gekozen))}>Gelezen ({gekozen.length})</Button>
          <Button size="sm" variant="outline-secondary" onClick={() => doe(acties.markeer(gekozen, false))}>Ongelezen</Button>
        </>}
      </div>

      {fout && <Alert variant="danger">{fout}</Alert>}
      {nietBeschikbaar && <Alert variant="info">Deze server kent nog geen meldingen.</Alert>}
      {q.isError && !nietBeschikbaar && <Alert variant="danger">{q.error.message}</Alert>}
      {q.data && !meldingen.length && <Card body>Geen meldingen.</Card>}
      <ListGroup>
        {meldingen.map((m) => (
          <ListGroup.Item key={m.id} className="d-flex align-items-start gap-3">
            <Form.Check aria-label={`Selecteer ${m.titel}`} checked={gekozen.includes(m.id)} onChange={(e) => setGekozen(e.target.checked ? [...gekozen, m.id] : gekozen.filter((id) => id !== m.id))} />
            {m.poster && <img src={m.poster} alt="" width={40} referrerPolicy="no-referrer" className="rounded" />}
            <div className="flex-grow-1 text-break">
              <div className={m.gelezen ? '' : 'fw-bold'}>
                <Badge bg={ERNST[m.ernst] ?? 'secondary'} className="me-2">{SOORTEN[m.soort] ?? m.soort}</Badge>
                {m.link ? <Link to={m.link} onClick={() => { if (!m.gelezen) doe(acties.markeer([m.id])) }}>{m.titel}</Link> : m.titel}
              </div>
              <div>{m.tekst}</div>
              <div className="small text-muted">{new Date(m.tijd).toLocaleString('nl-NL')}</div>
            </div>
            <Button size="sm" variant="outline-secondary" aria-label={`${m.titel} verwijderen`} onClick={() => doe(acties.verwijder(m.id))}>✕</Button>
          </ListGroup.Item>
        ))}
      </ListGroup>
      {paginas > 1 && (
        <div className="d-flex justify-content-center align-items-center gap-2 my-3">
          <Button size="sm" variant="outline-secondary" disabled={pagina <= 1} onClick={() => setPagina(pagina - 1)}>Vorige</Button>
          <span className="small">Pagina {pagina} van {paginas}</span>
          <Button size="sm" variant="outline-secondary" disabled={pagina >= paginas} onClick={() => setPagina(pagina + 1)}>Volgende</Button>
        </div>
      )}
    </div>
  )
}

export default MeldingenPagina
