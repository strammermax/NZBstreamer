// De audiobestanden van een release als afspeellijst; elk nummer komt rechtstreeks van de newsserver.
import { useQuery } from '@tanstack/react-query'
import { Alert, Button, ListGroup } from 'react-bootstrap'
import { grootte } from '@/onderdelen/opmaak'
import type { NzbInfo } from '@/api/typen'
import { useMuziekspeler } from '@/onderdelen/muziek/context'

type Nummer = { naam: string; bytes: number | null }
type Inhoud = { bestanden?: { naam: string; grootte: number | null }[]; melding?: string }

const AUDIO = /\.(mp3|flac|m4a|aac|ogg|opus|wav)$/i
const kort = (naam: string) => naam.split(/[\\/]/).pop() ?? naam
const opVolgorde = (a: Nummer, b: Nummer) => a.naam.localeCompare(b.naam, 'nl', { numeric: true, sensitivity: 'base' })

async function inArchief(id: string): Promise<Nummer[]> {
  const antwoord = await fetch(`/api/nzb/${encodeURIComponent(id)}/inhoud`)
  const gegevens = (await antwoord.json().catch(() => null)) as Inhoud | null
  if (!antwoord.ok) throw new Error(gegevens?.melding ?? 'De inhoud van het archief kon niet worden gelezen.')
  return (gegevens?.bestanden ?? []).map((b) => ({ naam: b.naam, bytes: b.grootte }))
}

const Hoes = ({ src }: { src: string }) => <img src={src} alt="" loading="lazy" referrerPolicy="no-referrer" width={40} height={40} className="rounded flex-shrink-0" style={{ objectFit: 'cover' }} onError={(e) => { e.currentTarget.style.visibility = 'hidden' }} />

const Post = ({ nzb, hoes }: { nzb: NzbInfo; hoes: string }) => {
  const los = nzb.bestanden.filter((b) => AUDIO.test(b.naam)).map((b) => ({ naam: b.naam, bytes: b.grootte }))
  const ingepakt = !los.length && nzb.bestanden.some((b) => /\.(rar|r\d{2,3})$/i.test(b.naam))
  const archief = useQuery({ queryKey: ['muziek-inhoud', nzb.id], queryFn: () => inArchief(nzb.id), enabled: ingepakt, retry: false, staleTime: Infinity })
  const nummers = (ingepakt ? (archief.data ?? []).filter((b) => AUDIO.test(b.naam)) : los).sort(opVolgorde)
  const { huidig, speel } = useMuziekspeler()
  const adres = (naam: string) => `/api/stream/${encodeURIComponent(nzb.id)}?bestand=${encodeURIComponent(naam)}`
  const sporen = nummers.map((n) => ({ src: adres(n.naam), titel: kort(n.naam).replace(AUDIO, ''), hoes }))

  if (archief.isFetching) return <p role="status" className="mb-0">Inhoud van het archief lezen…</p>
  if (archief.isError) return <Alert variant="warning" className="mb-0">{archief.error.message} Download het album met DDL.</Alert>
  if (!nummers.length) return <p className="mb-0">Geen afspeelbare muziekbestanden gevonden. Download de release met DDL.</p>

  return (
    <>
      <div className="d-flex flex-wrap align-items-center gap-2 mb-2">
        <span className="fw-bold me-auto">{nummers.length} {nummers.length === 1 ? 'nummer' : 'nummers'}</span>
        <Button size="sm" variant="success" onClick={() => speel(sporen, 0)}>▶ Alles afspelen</Button>
      </div>
      <ListGroup>
        {nummers.map((n, i) => (
          <ListGroup.Item key={n.naam} active={huidig?.src === adres(n.naam)} className="d-flex align-items-center gap-2 py-1">
            <button type="button" className="btn btn-link text-reset text-decoration-none text-start d-flex align-items-center gap-3 flex-grow-1 p-0" aria-current={huidig?.src === adres(n.naam)} onClick={() => speel(sporen, i)}>
              <span style={{ minWidth: '2rem' }}>{i + 1}</span>
              <Hoes src={hoes} />
              <span className="text-break me-auto">
                <span className="d-block fw-bold">{kort(n.naam).replace(AUDIO, '')}</span>
                <span className="small opacity-75">{[n.naam.split(/[\\/]/).slice(0, -1).join(' / '), n.bytes !== null ? grootte(n.bytes) : ''].filter(Boolean).join(' · ')}</span>
              </span>
            </button>
            <a className="btn btn-sm btn-outline-secondary" href={adres(n.naam)} download={kort(n.naam)} aria-label={`${kort(n.naam)} downloaden`} title="Dit nummer downloaden">⬇</a>
          </ListGroup.Item>
        ))}
      </ListGroup>
    </>
  )
}

type Props = { nzb: NzbInfo | undefined; hoes: string; laden: boolean; mislukt: boolean }

const Muziek = ({ nzb, hoes, laden, mislukt }: Props) => {
  if (nzb) return <Post key={nzb.id} nzb={nzb} hoes={hoes} />
  if (laden) return <p role="status" className="mb-0">NZB ophalen…</p>
  return <p className="mb-0">{mislukt ? 'De NZB kon niet worden opgehaald.' : 'Deze spot heeft geen NZB.'}</p>
}

export default Muziek
