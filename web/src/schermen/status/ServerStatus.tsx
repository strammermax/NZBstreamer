import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from './ServerStatus.module.css'

/** Toont of de server bereikbaar is; ververst elke 30 s. */
export function ServerStatus() {
  const { data, isPending, isError } = useQuery({
    queryKey: ['gezondheid'],
    queryFn: api.gezondheid,
    refetchInterval: 30_000,
  })
  const uitslagen = useQuery({ queryKey: ['beschikbaarheid-lijst'], queryFn: api.beschikbaarheidLijst, retry: false, refetchInterval: 60_000 })
  const serverLabel = isPending ? <span className={styles.status}>Server: verbinden…</span>
    : isError || data.status !== 'ok' ? <span className={`${styles.status} ${styles.fout}`}>Server: niet bereikbaar</span>
      : <span className={`${styles.status} ${styles.ok}`}>Server: ok (v{data.versie})</span>
  return <div className={styles.wrap}>
    {serverLabel}
    {Boolean(uitslagen.data?.length) && <details className={styles.overzicht}>
      <summary>Usenet: {uitslagen.data!.length} uitslagen</summary>
      <ul>{uitslagen.data!.slice(0, 10).map(r => <li key={r.nzbId}>
        <a href={`#/nzb/${encodeURIComponent(r.nzbId)}`}>{r.compleet ? 'Compleet' : `${r.percentage.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}%`} · {r.ontbrekend} ontbrekend</a>
      </li>)}</ul>
    </details>}
  </div>
}
