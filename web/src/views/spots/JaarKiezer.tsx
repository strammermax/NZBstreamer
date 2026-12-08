// Jaar kiezen uit een raster; een bereik (2005-2010) kun je typen.
import { useEffect, useState } from 'react'
import { Button, Dropdown, Form } from 'react-bootstrap'

const NU = new Date().getFullYear()
const PER_BLAD = 12
// Blad 0 bevat de laatste twaalf jaar, elk volgend blad gaat verder terug.
const bladVan = (jaar: number) => (jaar > 0 && jaar <= NU ? Math.floor((NU - jaar) / PER_BLAD) : 0)

const JaarKiezer = ({ waarde, kies }: { waarde: string; kies: (jaar: string) => void }) => {
  const [open, setOpen] = useState(false)
  const [tekst, setTekst] = useState(waarde)
  const [blad, setBlad] = useState(0)
  useEffect(() => { setTekst(waarde); setBlad(bladVan(parseInt(waarde, 10))) }, [waarde, open])

  const neem = (jaar: string) => {
    setOpen(false)
    if (jaar !== waarde) kies(jaar)
  }
  const eind = NU - blad * PER_BLAD
  const jaren = Array.from({ length: PER_BLAD }, (_, i) => eind - PER_BLAD + 1 + i)

  return (
    <Dropdown show={open} onToggle={setOpen} autoClose="outside">
      <Dropdown.Toggle size="sm" variant={waarde ? 'primary' : 'outline-secondary'} aria-label="Jaar kiezen">{waarde || 'Jaar'}</Dropdown.Toggle>
      <Dropdown.Menu className="p-2" style={{ width: '15rem' }}>
        <div className="d-flex align-items-center justify-content-between mb-2">
          <Button size="sm" variant="outline-secondary" aria-label="Eerdere jaren" disabled={jaren[0] <= 1900} onClick={() => setBlad(blad + 1)}>‹</Button>
          <span className="small fw-bold">{jaren[0]} – {eind}</span>
          <Button size="sm" variant="outline-secondary" aria-label="Latere jaren" disabled={blad === 0} onClick={() => setBlad(blad - 1)}>›</Button>
        </div>
        <div className="d-grid gap-1 mb-2" style={{ gridTemplateColumns: 'repeat(3, 1fr)' }}>
          {jaren.map((j) => <Button key={j} size="sm" variant={waarde === String(j) ? 'primary' : 'outline-secondary'} aria-pressed={waarde === String(j)} onClick={() => neem(String(j))}>{j}</Button>)}
        </div>
        <Form onSubmit={(e) => { e.preventDefault(); neem(tekst.trim()) }}>
          <Form.Control size="sm" aria-label="Jaar of jaarbereik" placeholder="Bereik, bijv. 2005-2010" value={tekst} onChange={(e) => setTekst(e.target.value)} />
        </Form>
        {waarde && <Button size="sm" variant="link" className="p-0 mt-2" onClick={() => neem('')}>Alle jaren</Button>}
      </Dropdown.Menu>
    </Dropdown>
  )
}

export default JaarKiezer
