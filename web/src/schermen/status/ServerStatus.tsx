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
  if (isPending) return <span className={styles.status}>Server: verbinden…</span>
  if (isError || data.status !== 'ok') return <span className={`${styles.status} ${styles.fout}`}>Server: niet bereikbaar</span>
  return <span className={`${styles.status} ${styles.ok}`}>Server: ok (v{data.versie})</span>
}
