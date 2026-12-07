// De andere seizoenen en afleveringen van deze serie die ook in je spots staan.
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { ListGroup } from 'react-bootstrap'
import ComponentCard from '@/components/ComponentCard'

type Spot = { messageId: string; titel: string }
type Deel = { naam: string; seizoen: number; aflevering: number | null }

// Zelfde herkenning als de server (ReleaseNaam): S02E05, 2x05, Seizoen 2, Season 2 Episode 5.
const SERIE = /\bS(\d{1,2})\s?(?:E(\d{1,3}))?\b|\b(\d{1,2})x(\d{2})\b|\b(?:seizoen|season)\s?(\d{1,2})\b(?:[\s\-,]*(?:aflevering|episode|afl|ep)\s?(\d{1,3})\b)?/i

const normaal = (tekst: string) => tekst.normalize('NFD').replace(/[\u0300-\u036f'’]/g, '').toLowerCase().replace(/&/g, ' and ').replace(/[^a-z0-9]+/g, ' ').trim()

function lees(titel: string): Deel | null {
  const tekst = titel.replace(/[._]+/g, ' ')
  const m = SERIE.exec(tekst)
  if (!m) return null
  const naam = tekst.slice(0, m.index).replace(/\b(19|20)\d\d\b\s*$/, '').replace(/^[\s\-–[\](){}]+|[\s\-–[\](){}]+$/g, '')
  const aflevering = m[2] ?? m[4] ?? m[6]
  return naam ? { naam, seizoen: Number(m[1] ?? m[3] ?? m[5]), aflevering: aflevering ? Number(aflevering) : null } : null
}

async function zoek(naam: string): Promise<Spot[]> {
  const vraag = new URLSearchParams({ q: naam, veld: 'titel', categorie: '0', perPagina: '100', gegroepeerd: 'false' })
  const antwoord = await fetch(`/api/spots?${vraag}`)
  if (!antwoord.ok) throw new Error('Zoeken is mislukt.')
  return ((await antwoord.json()) as { spots: Spot[] }).spots
}

const twee = (n: number) => String(n).padStart(2, '0')

const Seizoenen = ({ id, titel }: { id: string; titel: string }) => {
  const hier = lees(titel)
  const spots = useQuery({ queryKey: ['seizoenen', hier?.naam], queryFn: () => zoek(hier!.naam), enabled: Boolean(hier), retry: false })
  if (!hier || !spots.data) return null

  // Per seizoen en aflevering de eerste treffer (de nieuwste); de spot die openstaat gaat voor.
  const seizoenen = new Map<number, Map<number, Spot>>()
  for (const spot of spots.data) {
    const d = lees(spot.titel)
    if (!d || normaal(d.naam) !== normaal(hier.naam)) continue
    const delen = seizoenen.get(d.seizoen) ?? new Map<number, Spot>()
    if (!delen.has(d.aflevering ?? 0) || spot.messageId === id) delen.set(d.aflevering ?? 0, spot)
    seizoenen.set(d.seizoen, delen)
  }
  if (!seizoenen.size) return null
  const adres = (spot: Spot) => `/detail/${encodeURIComponent(spot.messageId)}`
  // Bij een losse aflevering: eerst de andere afleveringen van dit seizoen als lijst.
  const ditSeizoen = hier.aflevering === null ? [] : [...(seizoenen.get(hier.seizoen) ?? [])].filter(([aflevering]) => aflevering > 0).sort((a, b) => a[0] - b[0])
  const overige = [...seizoenen].filter(([seizoen]) => !ditSeizoen.length || seizoen !== hier.seizoen).sort((a, b) => a[0] - b[0])
  const heel = ditSeizoen.length ? seizoenen.get(hier.seizoen)?.get(0) : undefined

  return (
    <ComponentCard title={<h2>Seizoenen <span className="fw-light"><i>staan ook in je spots</i></span></h2>} toolbox zonderSluiten onthoud="nzbs_paneel_seizoenen">
      <div className="panel-content">
        {ditSeizoen.length > 0 && (
          <>
            <p className="fw-bold mb-2">Seizoen {hier.seizoen}: {ditSeizoen.length} {ditSeizoen.length === 1 ? 'aflevering' : 'afleveringen'}</p>
            <ListGroup className="mb-3" style={{ maxHeight: '20rem', overflowY: 'auto' }}>
              {ditSeizoen.map(([aflevering, spot]) => (
                <Link key={aflevering} to={adres(spot)} className={`list-group-item list-group-item-action d-flex gap-3 ${spot.messageId === id ? 'active' : ''}`} aria-current={spot.messageId === id ? 'page' : undefined}>
                  <strong>E{twee(aflevering)}</strong>
                  <span className="text-break">{spot.titel}</span>
                </Link>
              ))}
            </ListGroup>
            {heel && <Link className="btn btn-sm btn-outline-secondary mb-3" to={adres(heel)}>Heel seizoen {hier.seizoen}</Link>}
          </>
        )}
        {overige.map(([seizoen, delen]) => (
          <div key={seizoen} className="d-flex align-items-start gap-3 mb-2">
            <strong className="text-nowrap pt-1" style={{ minWidth: '6rem' }}>Seizoen {seizoen}</strong>
            <div className="d-flex flex-wrap gap-1">
              {[...delen].sort((x, y) => x[0] - y[0]).map(([aflevering, spot]) => (
                <Link key={aflevering} to={adres(spot)} title={spot.titel} className={`btn btn-sm ${spot.messageId === id ? 'btn-primary' : 'btn-outline-secondary'}`} aria-current={spot.messageId === id ? 'page' : undefined}>
                  {aflevering ? `E${twee(aflevering)}` : 'Hele seizoen'}
                </Link>
              ))}
            </div>
          </div>
        ))}
      </div>
    </ComponentCard>
  )
}

export default Seizoenen
