import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from './Bibliotheek.module.css'

export function Bibliotheek() {
  const cache = useQueryClient()
  const lijst = useQuery({ queryKey: ['bibliotheek'], queryFn: api.bibliotheek, retry: false })
  const verwijderen = useMutation({ mutationFn: api.bibliotheekVerwijderen, onSuccess: () => cache.invalidateQueries({ queryKey: ['bibliotheek'] }) })
  return <main className={styles.pagina}>
    <h2>Bibliotheek</h2>
    {lijst.isPending && <p role="status">Bibliotheek laden…</p>}
    {lijst.isError && <p role="alert">{lijst.error.message || 'De bibliotheek kon niet worden geladen.'}</p>}
    {lijst.data?.length === 0 && <p>Er staan nog geen films of afleveringen in de bibliotheek.</p>}
    {lijst.data && lijst.data.length > 0 && <ul className={styles.lijst}>{lijst.data.map(item => <li key={item.nzbId}>
      <div><strong>{item.titel}</strong><small>{item.pad}</small><time dateTime={item.toegevoegd}>{new Date(item.toegevoegd).toLocaleString('nl-NL')}</time></div>
      <button type="button" onClick={() => verwijderen.mutate(item.nzbId)} disabled={verwijderen.isPending}>Verwijderen</button>
    </li>)}</ul>}
    {verwijderen.isError && <p role="alert">{verwijderen.error.message}</p>}
  </main>
}
