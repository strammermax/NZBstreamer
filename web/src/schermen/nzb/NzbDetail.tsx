import { useMutation, useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from './Nzb.module.css'
import { UsenetBeschikbaarheid } from '../../onderdelen/UsenetBeschikbaarheid'
import { BibliotheekKnop } from '../../onderdelen/BibliotheekKnop'

function grootte(n: number) { return n >= 1e9 ? `${(n / 1e9).toFixed(2)} GB` : `${(n / 1e6).toFixed(1)} MB` }
export function NzbDetail({ id }: { id: string }) {
  const q = useQuery({ queryKey: ['nzb', id], queryFn: () => api.nzb(id) })
  const sab = useMutation({ mutationFn: () => api.sabnzbdNzbToevoegen(id) })
  const download = useQuery({
    queryKey: ['download', id], queryFn: () => api.downloadStatus(id), retry: false,
    refetchInterval: q => q.state.data && !['klaar', 'fout'].includes(q.state.data.fase) ? 1500 : false,
  })
  if (q.isPending) return <main className={styles.pagina}>NZB laden…</main>
  if (q.isError) return <main className={styles.pagina}><p role="alert">{q.error.message}</p></main>
  const rar = q.data.bestanden.some(b => /\.rar$|\.r\d{2,3}$/i.test(b.naam))
  return <main className={styles.pagina}>
    <a href="#/">← Terug</a><h2>{q.data.video || q.data.bestanden[0]?.naam || 'NZB'}</h2>
    <a href={api.nzbBestandUrl(id)} download={`${id}.nzb`}>NZB-bestand downloaden</a>
    <UsenetBeschikbaarheid key={id} nzbId={id} />
    <BibliotheekKnop key={`bibliotheek-${id}`} nzbId={id} />
    <div className={styles.sabActies}>
      <button type="button" onClick={() => sab.mutate()} disabled={sab.isPending}>{sab.isPending ? 'Naar SABnzbd sturen…' : '⬇ Naar SABnzbd sturen'}</button>
      <a href="#/downloads">Wachtrij bekijken</a>
      {sab.isError && <p role="alert">{sab.error.message}</p>}
      {sab.isSuccess && <p role="status">Verzonden naar SABnzbd: {sab.data.naam}</p>}
    </div>
    {q.data.wachtwoord && <p className={styles.uitleg} role="status">🔑 Wachtwoord zit in de NZB</p>}
    {q.data.video === null && rar && <p className={styles.uitleg}>Deze release moet eerst volledig worden gedownload om af te spelen.</p>}
    {download.data && !['klaar', 'fout'].includes(download.data.fase) && <div className={styles.uitleg} role="status">
      <p>{download.data.fase === 'herstellen' ? 'Herstellen…' : download.data.fase === 'uitpakken' ? 'Uitpakken…' : download.data.fase === 'wachten' ? 'Wachten…' : 'Downloaden…'} {download.data.procent}%</p>
      <progress max={100} value={download.data.procent} aria-label="Downloadvoortgang" />
    </div>}
    {download.data?.fase === 'fout' && <p role="alert">{download.data.melding || 'Downloaden is mislukt.'}</p>}
    <button className={styles.play} onClick={() => { window.location.hash = `/afspelen/${encodeURIComponent(id)}` }}>
      {download.data?.fase === 'klaar' ? '▶ Afspelen (gedownload)' : '▶ Afspelen'}
    </button>
    <h3>Bestanden ({q.data.bestanden.length})</h3>
    <ul className={styles.lijst}>{q.data.bestanden.map((b, i) => {
      const afspeelbaar = /\.(mkv|mp4|avi|m4v|mov|wmv)$/i.test(b.naam)
      return <li key={`${b.naam}-${i}`}><span>{b.naam}{b.ontbrekend > 0 && <strong className={styles.waarschuwing}> ⚠ {b.ontbrekend} ontbrekend</strong>}</span><small>{grootte(b.grootte)} · {b.segmenten} segmenten</small>{afspeelbaar && <a href={`#/afspelen/${encodeURIComponent(id)}?bestand=${encodeURIComponent(b.naam)}`}>▶ Dit bestand afspelen</a>}</li>
    })}</ul>
  </main>
}
