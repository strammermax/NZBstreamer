import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from './Speler.module.css'

export function Speler({ releaseId }: { releaseId: string }) {
  const { data } = useQuery({
    queryKey: ['stream', releaseId],
    queryFn: () => api.streamStatus(releaseId),
    refetchInterval: q => (q.state.data?.status === 'bezig' ? 1500 : false),
  })
  return (
    <div className={styles.pagina}>
      <button className={styles.terug} onClick={() => history.back()}>← Terug</button>
      {data?.status === 'klaar'
        ? <video className={styles.video} src={api.streamUrl(releaseId)} controls autoPlay />
        : data?.status === 'fout'
          ? <p role="alert">Streamen lukt niet: {data.fout}</p>
          : <div className={styles.wacht} role="status">
              <h2>Wordt voorbereid…</h2>
              <progress max={100} value={data?.procent ?? 0} />
              <p>{data?.procent ?? 0}%</p>
            </div>}
    </div>
  )
}
