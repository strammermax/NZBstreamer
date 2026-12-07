// De glazen kaart van de template, voor aanmelden en het eerste account.
import type { FormEvent, ReactNode } from 'react'
import { Alert, Button, Col, FormControl, FormLabel, Row } from 'react-bootstrap'

export const Veld = ({ id, label, uitleg, ...rest }: { id: string; label: string; uitleg?: string; type?: string; value: string; autoComplete: string; required?: boolean; minLength?: number; onChange: (w: string) => void }) => (
  <div className="mb-3">
    <FormLabel htmlFor={id}>{label}</FormLabel>
    <FormControl {...rest} id={id} size="lg" maxLength={id === 'naam' ? 64 : 1024} className="text-white bg-dark border-light border-opacity-25 bg-opacity-25" onChange={(e) => rest.onChange(e.target.value)} />
    {uitleg && <div className="small opacity-50 mt-1">{uitleg}</div>}
  </div>
)

const AanmeldKaart = ({ titel, uitleg, knop, bezig, fout, verstuur, children }: { titel: string; uitleg: string; knop: string; bezig: boolean; fout: string; verstuur: () => void; children: ReactNode }) => (
  <Row className="justify-content-center">
    <Col xs={11} md={8} lg={6} xl={4}>
      <div className="login-card p-4 p-md-6 bg-dark bg-opacity-50 translucent-dark rounded-4">
        <h2 className="text-center mb-4">{titel}</h2>
        <p className="text-center text-white opacity-50 mb-4">{uitleg}</p>
        <form onSubmit={(e: FormEvent) => { e.preventDefault(); verstuur() }}>
          {children}
          {fout && <Alert variant="danger" className="py-2">{fout}</Alert>}
          <div className="d-grid">
            <Button type="submit" variant="primary" size="lg" className="bg-primary bg-opacity-75" disabled={bezig}>{bezig ? 'Even wachten…' : knop}</Button>
          </div>
        </form>
      </div>
    </Col>
  </Row>
)

export default AanmeldKaart
