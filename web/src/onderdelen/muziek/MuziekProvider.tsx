// Eén muziekspeler onderaan de indeling: de muziek loopt door terwijl je bladert.
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useLocation } from 'react-router'
import { Alert, Button, Card } from 'react-bootstrap'
import { MuziekContext, type Spoor } from './context'

const MuziekProvider = ({ children }: { children: ReactNode }) => {
  const [lijst, setLijst] = useState<Spoor[]>([])
  const [nu, setNu] = useState(0)
  const [fout, setFout] = useState('')
  const audio = useRef<HTMLAudioElement>(null)
  const huidig = lijst[nu] ?? null
  const { pathname } = useLocation()

  // Niet twee geluiden door elkaar: bij de videospeler gaat de muziek op pauze.
  useEffect(() => {
    if (pathname.startsWith('/afspelen/') || pathname.startsWith('/speler/')) audio.current?.pause()
  }, [pathname])

  const speel = (nieuw: Spoor[], vanaf: number) => { setFout(''); setLijst(nieuw); setNu(vanaf) }
  const ga = (i: number) => { setFout(''); if (i >= 0 && i < lijst.length) setNu(i) }

  // Waarom het niet speelt, staat in het antwoord van de server.
  const mislukt = async (src: string) => {
    const antwoord = await fetch(src, { headers: { Range: 'bytes=0-0' } }).catch(() => null)
    const gegevens = antwoord && !antwoord.ok ? ((await antwoord.json().catch(() => null)) as { melding?: string } | null) : null
    if (antwoord?.ok) await antwoord.body?.cancel()
    setFout(gegevens?.melding ?? 'Je browser kan dit nummer niet afspelen. Download het met DDL.')
  }

  return (
    <MuziekContext.Provider value={{ huidig, speel }}>
      {children}
      {huidig && (
        <>
          {/* ruimte zodat de balk de onderkant van de pagina niet bedekt */}
          <div style={{ height: '5rem' }} />
          <Card className="muziekbalk shadow position-fixed bottom-0 start-50 translate-middle-x mb-2" style={{ width: 'min(60rem, calc(100% - 1rem))', zIndex: 1040 }}>
            <Card.Body className="py-2">
              {fout && <Alert variant="danger" className="py-1 mb-2">{fout}</Alert>}
              <div className="d-flex align-items-center gap-2">
                <img src={huidig.hoes} alt="" width={40} height={40} className="rounded flex-shrink-0" style={{ objectFit: 'cover' }} onError={(e) => { e.currentTarget.style.visibility = 'hidden' }} onLoad={(e) => { e.currentTarget.style.visibility = 'visible' }} />
                <span className="text-truncate fw-bold d-none d-md-block" style={{ maxWidth: '16rem' }} title={huidig.titel}>{huidig.titel}</span>
                <Button size="sm" variant="outline-secondary" aria-label="Vorig nummer" disabled={nu === 0} onClick={() => ga(nu - 1)}>⏮</Button>
                <audio ref={audio} key={huidig.src} className="flex-grow-1" style={{ minWidth: 0 }} controls autoPlay src={huidig.src} onEnded={() => ga(nu + 1)} onError={() => void mislukt(huidig.src)} />
                <Button size="sm" variant="outline-secondary" aria-label="Volgend nummer" disabled={nu >= lijst.length - 1} onClick={() => ga(nu + 1)}>⏭</Button>
                <Button size="sm" variant="outline-secondary" aria-label="Muziekspeler sluiten" title="Stoppen" onClick={() => { setLijst([]); setNu(0) }}>✕</Button>
              </div>
            </Card.Body>
          </Card>
        </>
      )}
    </MuziekContext.Provider>
  )
}

export default MuziekProvider
