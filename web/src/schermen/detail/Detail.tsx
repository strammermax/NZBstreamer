import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import { grootte } from '../../onderdelen/opmaak'
import { ga } from '../../onderdelen/route'
import styles from './Detail.module.css'

export function Detail({ id }: { id: string }) {
  const { data: f, isPending, isError } = useQuery({ queryKey: ['film', id], queryFn: () => api.film(id) })
  if (isPending) return <p className={styles.pagina}>Laden…</p>
  if (isError) return <p className={styles.pagina} role="alert">Deze film is niet gevonden.</p>
  return (
    <div className={styles.pagina}>
      <button className={styles.terug} onClick={() => history.back()}>← Terug</button>
      <div className={styles.kop}>
        <img src={f.poster} alt="" />
        <div>
          <h2>{f.titel} {f.jaar && <span className={styles.jaar}>({f.jaar})</span>}</h2>
          <p className={styles.meta}>{[f.duurMin && `${f.duurMin} min`, f.genres.join(', ')].filter(Boolean).join(' · ')}</p>
          <p>{f.beschrijving}</p>
          <h3>Releases</h3>
          <ul className={styles.releases}>
            {f.releases.map(r => (
              <li key={r.id}>
                <span className={styles.naam}>{r.naam}</span>
                <span>{r.kwaliteit}</span>
                <span>{grootte(r.grootte)}</span>
                <button onClick={() => ga(`/afspelen/${encodeURIComponent(r.id)}`)}>▶ Afspelen</button>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </div>
  )
}
