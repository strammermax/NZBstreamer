// Regisseur, cast en "meer zoals dit" (alleen titels waarvan je ook zelf een spot hebt).
import { useQuery } from '@tanstack/react-query'
import { Card } from 'react-bootstrap'
import ComponentCard from '@/components/ComponentCard'
import { Link } from 'react-router'

type Persoon = { naam: string; rol: string | null; foto: string | null; id: number | null }
type Eigen = { messageId: string; titel: string; jaar: number | null; poster: string | null; waardering: number | null }
type Extra = { regie: Persoon[]; cast: Persoon[]; verwant: Eigen[] }

async function haalExtra(id: string): Promise<Extra> {
  const antwoord = await fetch(`/api/spots/${encodeURIComponent(id)}/extra`)
  if (!antwoord.ok) {
    const fout = (await antwoord.json().catch(() => null)) as { melding?: string } | null
    throw new Error(fout?.melding ?? 'Cast kon niet worden opgehaald.')
  }
  return (await antwoord.json()) as Extra
}

const CastEnMeer = ({ id, deel }: { id: string; deel: 'cast' | 'meer' }) => {
  const extra = useQuery({ queryKey: ['spot-extra', id], queryFn: () => haalExtra(id), retry: false })
  if (deel === 'meer' && !extra.data) return null
  if (extra.isPending) return <p className="text-muted" role="status">Cast ophalen…</p>
  if (extra.isError)
    return (
      <p className="text-muted">
        Geen cast: {extra.error.message} <Link to="/instellingen?tab=posters">Naar Posters</Link>
      </p>
    )
  const personen = [...extra.data.regie, ...extra.data.cast]
  return (
    <>
      {deel === 'cast' && personen.length > 0 && (
        <ComponentCard title={<h2>Cast en regie</h2>} toolbox zonderSluiten onthoud="nzbs_paneel_cast">
        <div className="panel-content detail-rij">
          {personen.map((p, i) => (
            <a key={`${p.naam}-${i}`} className="detail-persoon" href={p.id ? `https://www.themoviedb.org/person/${p.id}` : undefined}
              target="_blank" rel="noopener noreferrer" title={p.id ? `${p.naam} op TMDB` : undefined}>
              {p.foto ? <img src={p.foto} alt="" loading="lazy" /> : <span className="detail-letter" aria-hidden="true">{p.naam.charAt(0)}</span>}
              <strong>{p.naam}</strong>
              {p.rol && <small className="text-muted">{p.rol}</small>}
            </a>
          ))}
        </div>
        </ComponentCard>
      )}
      {deel === 'meer' && extra.data.verwant.length > 0 && (
        <ComponentCard title={<h2>Meer zoals dit <span className="fw-light"><i>staan ook in je spots</i></span></h2>} toolbox zonderSluiten onthoud="nzbs_paneel_meer">
          <div className="panel-content detail-rij">
            {extra.data.verwant.map((v) => (
              <Link key={v.messageId} to={`/detail/${encodeURIComponent(v.messageId)}`} className="detail-verwant" title={v.titel}>
                <Card className="shadow-sm">
                  {v.poster ? <img src={v.poster} alt="" loading="lazy" /> : <span className="detail-letter">{v.titel.charAt(0)}</span>}
                </Card>
                <span>{v.titel}</span>
                <small className="text-muted">{[v.jaar, v.waardering && `★ ${v.waardering.toLocaleString('nl-NL')}`].filter(Boolean).join(' · ')}</small>
              </Link>
            ))}
          </div>
        </ComponentCard>
      )}
    </>
  )
}

export default CastEnMeer
