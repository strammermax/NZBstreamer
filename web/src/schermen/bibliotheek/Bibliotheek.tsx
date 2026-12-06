import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from './Bibliotheek.module.css'

export function Bibliotheek() {
  const cache = useQueryClient()
  const [filter, zetFilter] = useState<'alles' | 'automatisch' | 'zelf'>('alles')
  const lijst = useQuery({ queryKey: ['bibliotheek'], queryFn: api.bibliotheek, retry: false })
  const verwijderen = useMutation({ mutationFn: api.bibliotheekVerwijderen, onSuccess: () => cache.invalidateQueries({ queryKey: ['bibliotheek'] }) })
  const zichtbaar = (lijst.data ?? []).filter(item => filter === 'alles' || (filter === 'automatisch' ? item.automatisch === true : item.automatisch !== true))
  return <main className={styles.pagina}>
    <h2>Bibliotheek</h2>
    {lijst.isPending && <p role="status">Bibliotheek laden…</p>}
    {lijst.isError && <p role="alert">{lijst.error.message || 'De bibliotheek kon niet worden geladen.'}</p>}
    {lijst.data?.length === 0 && <p>Er staan nog geen films of afleveringen in de bibliotheek.</p>}
    {lijst.data && lijst.data.length > 0 && <>
      <label htmlFor="bibliotheek-filter">Tonen</label>{' '}
      <select id="bibliotheek-filter" value={filter} onChange={e => zetFilter(e.target.value as typeof filter)}>
        <option value="alles">Alles</option><option value="automatisch">Automatisch</option><option value="zelf">Zelf toegevoegd</option>
      </select>
      {zichtbaar.length === 0 ? <p>Geen items in deze filter.</p> : <ul className={styles.lijst}>{zichtbaar.map(item => <li key={item.nzbId}>
      <div><strong>{item.titel}</strong><small>{item.pad}</small><time dateTime={item.toegevoegd}>{new Date(item.toegevoegd).toLocaleString('nl-NL')}</time></div>
      <span>{item.automatisch ? 'Automatisch' : 'Zelf toegevoegd'}</span>
      <button type="button" onClick={() => verwijderen.mutate(item.nzbId)} disabled={verwijderen.isPending}>Verwijderen</button>
    </li>)}</ul>}
    </>}
    {verwijderen.isError && <p role="alert">{verwijderen.error.message}</p>}
  </main>
}
