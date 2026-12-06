import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from './Nzb.module.css'

function grootte(n: number) { return n >= 1e9 ? `${(n / 1e9).toFixed(2)} GB` : `${(n / 1e6).toFixed(1)} MB` }
export function NzbDetail({ id }: { id: string }) {
  const q = useQuery({ queryKey: ['nzb', id], queryFn: () => api.nzb(id) })
  if (q.isPending) return <main className={styles.pagina}>NZB laden…</main>
  if (q.isError) return <main className={styles.pagina}><p role="alert">{q.error.message}</p></main>
  const rar = q.data.bestanden.some(b => /\.rar$|\.r\d{2,3}$/i.test(b.naam))
  return <main className={styles.pagina}>
    <a href="#/">← Terug</a><h2>{q.data.video || q.data.bestanden[0]?.naam || 'NZB'}</h2>
    {q.data.wachtwoord && <p className={styles.uitleg} role="status">🔑 Wachtwoord zit in de NZB</p>}
    {q.data.video === null && rar && <p className={styles.uitleg}>Film zit in een RAR-archief; de server pakt hem tijdens het kijken uit.</p>}
    <button className={styles.play} onClick={() => { window.location.hash = `/afspelen/${encodeURIComponent(id)}` }}>▶ Afspelen</button>
    <h3>Bestanden ({q.data.bestanden.length})</h3>
    <ul className={styles.lijst}>{q.data.bestanden.map((b, i) => <li key={`${b.naam}-${i}`}><span>{b.naam}{b.ontbrekend > 0 && <strong className={styles.waarschuwing}> ⚠ {b.ontbrekend} ontbrekend</strong>}</span><small>{grootte(b.grootte)} · {b.segmenten} segmenten</small></li>)}</ul>
  </main>
}
