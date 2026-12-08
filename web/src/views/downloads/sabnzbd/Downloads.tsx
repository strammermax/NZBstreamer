import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../../api/client'
import styles from './Downloads.module.css'

export function Downloads() {
  const cache = useQueryClient()
  const wachtrij = useQuery({ queryKey: ['sabnzbd-wachtrij'], queryFn: api.sabnzbdWachtrij, refetchInterval: 5000, retry: false })
  const actie = useMutation({ mutationFn: api.sabnzbdWachtrijActie, onSuccess: () => cache.invalidateQueries({ queryKey: ['sabnzbd-wachtrij'] }) })
  const verwijderen = useMutation({ mutationFn: api.sabnzbdWachtrijVerwijderen, onSuccess: () => cache.invalidateQueries({ queryKey: ['sabnzbd-wachtrij'] }) })
  const gepauzeerd = /pause/i.test(wachtrij.data?.status ?? '')
  return <main className={styles.pagina}>
    <header className={styles.kop}><div><h2>SABnzbd-wachtrij</h2><p>Voortgang van wat je naar SABnzbd stuurde</p></div>
      {wachtrij.data && <button type="button" onClick={() => actie.mutate(gepauzeerd ? 'resume' : 'pause')} disabled={actie.isPending}>{actie.isPending ? 'Bijwerken…' : gepauzeerd ? 'Hervatten' : 'Pauzeren'}</button>}
    </header>
    {wachtrij.isPending && <p role="status">SABnzbd-wachtrij laden…</p>}
    {wachtrij.isError && <div role="alert" className={styles.melding}><p>{wachtrij.error.message}</p><a href="#/instellingen?tab=sabnzbd">SABnzbd instellen</a> · <button type="button" onClick={() => void wachtrij.refetch()}>Opnieuw proberen</button></div>}
    {actie.isError && <p role="alert">{actie.error.message}</p>}
    {verwijderen.isError && <p role="alert">{verwijderen.error.message}</p>}
    {wachtrij.data && <>
      <div className={styles.samenvatting} aria-label="Wachtrijstatus"><span>Status: {wachtrij.data.status || 'Onbekend'}</span><span>Snelheid: {wachtrij.data.snelheid || '—'}</span><span>Resterend: {wachtrij.data.resterend || '—'}</span></div>
      {!wachtrij.data.items.length ? <p className={styles.leeg}>De SABnzbd-wachtrij is leeg.</p> : <ul className={styles.lijst}>
        {wachtrij.data.items.map(item => <li key={item.id} className={styles.item}>
          <div className={styles.itemKop}><strong>{item.naam || 'NZB-download'}</strong><span>{item.status}</span></div>
          <progress max={100} value={Math.max(0, Math.min(100, item.procent))} aria-label={`Voortgang ${item.naam}`} />
          <div className={styles.itemVoet}><span>{item.procent.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}% · {item.grootte}</span><span>{item.resterend || '—'} resterend</span><button type="button" onClick={() => { if (window.confirm(`Verwijder “${item.naam}” uit de SABnzbd-wachtrij?`)) verwijderen.mutate(item.id) }} disabled={verwijderen.isPending}>Verwijderen</button></div>
        </li>)}
      </ul>}
    </>}
  </main>
}
