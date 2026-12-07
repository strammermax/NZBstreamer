// Gebruikersbeheer voor de beheerder, en je eigen wachtwoord wijzigen.
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Badge, Button, Col, Form, Modal, Row, Table } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'
import ComponentCard from '@/components/ComponentCard'
import { useAanmelding, naarStart } from '@/onderdelen/aanmelding'

type Gebruiker = { id: number; naam: string; rol: string }
const MINIMUM = 10

async function vraag<T>(url: string, method = 'GET', body?: unknown): Promise<T> {
  const r = await fetch(url, { method, headers: body ? { 'Content-Type': 'application/json' } : undefined, body: body ? JSON.stringify(body) : undefined })
  if (!r.ok) {
    const fout = (await r.json().catch(() => null)) as { melding?: string } | null
    throw new Error(fout?.melding ?? `De server antwoordde met ${r.status}.`)
  }
  return (r.status === 204 ? undefined : await r.json()) as T
}

const Rol = ({ waarde, zet, id }: { waarde: string; zet: (rol: string) => void; id: string }) => (
  <Form.Select id={id} value={waarde} onChange={(e) => zet(e.target.value)}>
    <option value="gebruiker">Gebruiker: kijken en downloaden</option>
    <option value="beheerder">Beheerder: alles, ook instellingen</option>
  </Form.Select>
)

const Gebruikers = () => {
  const aanmelding = useAanmelding()
  const a = aanmelding.data
  const beheerder = Boolean(a?.accountsAan && a.rol === 'beheerder')
  return (
    <div className="content-wrapper">
      <PageMeta title="Gebruikers" />
      <h1 className="subheader-title mb-3">Gebruikers</h1>
      {a && !a.accountsAan && (
        <Alert variant="info">
          Accounts staan uit: iedereen die de server kan bereiken, mag alles. <Link to="/auth/register">Maak het eerste account</Link> (dat wordt beheerder), daarna kun je hier gebruikers toevoegen.
        </Alert>
      )}
      {a?.accountsAan && (
        <Row className="g-3">
          {beheerder && <Col xl={8}><Lijst ik={a.naam} /></Col>}
          <Col xl={4}>
            {beheerder && <Nieuw />}
            <EigenWachtwoord />
          </Col>
        </Row>
      )}
    </div>
  )
}

const Lijst = ({ ik }: { ik: string | null }) => {
  const cache = useQueryClient()
  const lijst = useQuery({ queryKey: ['gebruikers'], queryFn: () => vraag<Gebruiker[]>('/api/gebruikers'), retry: false })
  const [wijzig, setWijzig] = useState<Gebruiker | null>(null)
  const [wis, setWis] = useState<Gebruiker | null>(null)
  const [wachtwoord, setWachtwoord] = useState('')

  const klaar = async (zelf: boolean) => {
    if (zelf) return naarStart()
    await cache.invalidateQueries({ queryKey: ['gebruikers'] })
    setWijzig(null)
    setWis(null)
    setWachtwoord('')
  }
  const opslaan = useMutation({
    mutationFn: (g: Gebruiker) => vraag(`/api/gebruikers/${g.id}`, 'PUT', { naam: g.naam.trim(), rol: g.rol, wachtwoord: wachtwoord || null }),
    onSuccess: (_d, g) => klaar(lijst.data?.find((x) => x.id === g.id)?.naam === ik),
  })
  const verwijder = useMutation({
    mutationFn: (g: Gebruiker) => vraag(`/api/gebruikers/${g.id}`, 'DELETE'),
    onSuccess: (_d, g) => klaar(g.naam === ik),
  })

  return (
    <ComponentCard title={<h2>Accounts <span className="fw-300"><i>{lijst.data?.length ?? '…'}</i></span></h2>} toolbox zonderSluiten>
      <div className="panel-content">
        {lijst.isError && <Alert variant="danger">{lijst.error.message}</Alert>}
        <Table hover responsive className="align-middle mb-0">
          <thead><tr><th>Naam</th><th>Rol</th><th><span className="visually-hidden">Acties</span></th></tr></thead>
          <tbody>
            {lijst.data?.map((g) => (
              <tr key={g.id}>
                <td>{g.naam}{g.naam === ik && <span className="text-muted"> (jij)</span>}</td>
                <td><Badge bg={g.rol === 'beheerder' ? 'primary' : 'secondary'}>{g.rol}</Badge></td>
                <td className="text-end text-nowrap">
                  <Button size="sm" variant="outline-primary" className="me-1" onClick={() => { opslaan.reset(); setWachtwoord(''); setWijzig(g) }}>Wijzigen</Button>
                  <Button size="sm" variant="outline-danger" onClick={() => { verwijder.reset(); setWis(g) }}>Verwijderen</Button>
                </td>
              </tr>
            ))}
          </tbody>
        </Table>
      </div>

      <Modal show={wijzig !== null} onHide={() => setWijzig(null)} centered>
        {wijzig && (
          <Form onSubmit={(e) => { e.preventDefault(); opslaan.mutate(wijzig) }}>
            <Modal.Header closeButton><Modal.Title>Gebruiker wijzigen</Modal.Title></Modal.Header>
            <Modal.Body>
              <Form.Label htmlFor="wijzig-naam">Naam</Form.Label>
              <Form.Control id="wijzig-naam" className="mb-3" required value={wijzig.naam} onChange={(e) => setWijzig({ ...wijzig, naam: e.target.value })} />
              <Form.Label htmlFor="wijzig-rol">Rol</Form.Label>
              <div className="mb-3"><Rol id="wijzig-rol" waarde={wijzig.rol} zet={(rol) => setWijzig({ ...wijzig, rol })} /></div>
              <Form.Label htmlFor="wijzig-wachtwoord">Nieuw wachtwoord</Form.Label>
              <Form.Control id="wijzig-wachtwoord" type="password" autoComplete="new-password" minLength={MINIMUM} value={wachtwoord} onChange={(e) => setWachtwoord(e.target.value)} />
              <Form.Text>Leeg laten = niet wijzigen.</Form.Text>
              {opslaan.isError && <Alert variant="danger" className="mt-3 mb-0">{opslaan.error.message}</Alert>}
            </Modal.Body>
            <Modal.Footer>
              <Button variant="secondary" onClick={() => setWijzig(null)}>Annuleren</Button>
              <Button type="submit" disabled={opslaan.isPending}>Opslaan</Button>
            </Modal.Footer>
          </Form>
        )}
      </Modal>

      <Modal show={wis !== null} onHide={() => setWis(null)} centered>
        <Modal.Header closeButton><Modal.Title>Gebruiker verwijderen</Modal.Title></Modal.Header>
        <Modal.Body>
          <p className="mb-0">Het account <strong>{wis?.naam}</strong> verwijderen? Dit kan niet ongedaan worden gemaakt.</p>
          {verwijder.isError && <Alert variant="danger" className="mt-3 mb-0">{verwijder.error.message}</Alert>}
        </Modal.Body>
        <Modal.Footer>
          <Button variant="secondary" onClick={() => setWis(null)}>Annuleren</Button>
          <Button variant="danger" disabled={verwijder.isPending} onClick={() => wis && verwijder.mutate(wis)}>Verwijderen</Button>
        </Modal.Footer>
      </Modal>
    </ComponentCard>
  )
}

const Nieuw = () => {
  const cache = useQueryClient()
  const leeg = { naam: '', wachtwoord: '', rol: 'gebruiker' }
  const [v, setV] = useState(leeg)
  const maak = useMutation({
    mutationFn: () => vraag<Gebruiker>('/api/gebruikers', 'POST', { ...v, naam: v.naam.trim() }),
    onSuccess: async () => { setV(leeg); await cache.invalidateQueries({ queryKey: ['gebruikers'] }) },
  })
  return (
    <ComponentCard title={<h2>Gebruiker toevoegen</h2>} toolbox zonderSluiten>
      <Form className="panel-content" onSubmit={(e: FormEvent) => { e.preventDefault(); maak.mutate() }}>
        <Form.Label htmlFor="nieuw-naam">Naam</Form.Label>
        <Form.Control id="nieuw-naam" className="mb-3" required autoComplete="off" value={v.naam} onChange={(e) => setV({ ...v, naam: e.target.value })} />
        <Form.Label htmlFor="nieuw-wachtwoord">Wachtwoord (minimaal {MINIMUM} tekens)</Form.Label>
        <Form.Control id="nieuw-wachtwoord" className="mb-3" type="password" required minLength={MINIMUM} autoComplete="new-password" value={v.wachtwoord} onChange={(e) => setV({ ...v, wachtwoord: e.target.value })} />
        <Form.Label htmlFor="nieuw-rol">Rol</Form.Label>
        <div className="mb-3"><Rol id="nieuw-rol" waarde={v.rol} zet={(rol) => setV({ ...v, rol })} /></div>
        {maak.isError && <Alert variant="danger">{maak.error.message}</Alert>}
        {maak.isSuccess && <Alert variant="success">Gebruiker {maak.data.naam} is toegevoegd.</Alert>}
        <Button type="submit" disabled={maak.isPending}>Toevoegen</Button>
      </Form>
    </ComponentCard>
  )
}

const EigenWachtwoord = () => {
  const [oud, setOud] = useState('')
  const [nieuw, setNieuw] = useState('')
  const wijzig = useMutation({
    mutationFn: () => vraag('/api/ik/wachtwoord', 'PUT', { oud, nieuw }),
    // De server meldt je na een wijziging af, dus meteen naar het aanmeldscherm.
    onSuccess: () => naarStart('/auth/login'),
  })
  return (
    <ComponentCard title={<h2>Mijn wachtwoord</h2>} toolbox zonderSluiten>
      <Form className="panel-content" onSubmit={(e: FormEvent) => { e.preventDefault(); wijzig.mutate() }}>
        <Form.Label htmlFor="eigen-oud">Huidig wachtwoord</Form.Label>
        <Form.Control id="eigen-oud" className="mb-3" type="password" required autoComplete="current-password" value={oud} onChange={(e) => setOud(e.target.value)} />
        <Form.Label htmlFor="eigen-nieuw">Nieuw wachtwoord</Form.Label>
        <Form.Control id="eigen-nieuw" className="mb-3" type="password" required minLength={MINIMUM} autoComplete="new-password" value={nieuw} onChange={(e) => setNieuw(e.target.value)} />
        {wijzig.isError && <Alert variant="danger">{wijzig.error.message}</Alert>}
        <Form.Text className="d-block mb-3">Daarna meld je je opnieuw aan.</Form.Text>
        <Button type="submit" disabled={wijzig.isPending}>Wachtwoord wijzigen</Button>
      </Form>
    </ComponentCard>
  )
}

export default Gebruikers
