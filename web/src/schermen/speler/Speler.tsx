import { useEffect, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { StreamMelding } from '../../api/typen'
import styles from './Speler.module.css'

const faseTekst = (fase: string) => ({ wachten: 'Wachten…', downloaden: 'Downloaden…', herstellen: 'Herstellen…', uitpakken: 'Uitpakken…' }[fase] || fase)

export function Speler({ releaseId }: { releaseId: string }) {
  const cache = useQueryClient()
  const [laden, setLaden] = useState(true)
  const [fout, setFout] = useState('')
  const [wachtwoordInvoer, setWachtwoordInvoer] = useState('')
  const [wachtwoord, setWachtwoord] = useState('')
  const [wachtwoordBron, setWachtwoordBron] = useState<'stream' | 'download' | null>(null)
  const [nzbBevatWachtwoord, setNzbBevatWachtwoord] = useState(false)
  const [downloadAanbieden, setDownloadAanbieden] = useState(false)
  const downloadKey = ['download', releaseId] as const
  const status = useQuery({
    queryKey: downloadKey,
    queryFn: ({ signal }) => api.downloadStatus(releaseId, signal),
    retry: false,
    refetchInterval: q => q.state.data && !['klaar', 'fout'].includes(q.state.data.fase) ? 1500 : false,
  })
  const starten = useMutation({
    mutationFn: (ww?: string) => api.downloadStart(releaseId, ww),
    onSuccess: data => { cache.setQueryData(downloadKey, data); setFout(''); setDownloadAanbieden(false) },
    onError: e => setFout(e instanceof Error ? e.message : 'Download starten is mislukt.'),
  })
  const verwijderen = useMutation({
    mutationFn: () => api.downloadVerwijderen(releaseId),
    onSuccess: () => { cache.setQueryData(downloadKey, null); window.location.hash = `/nzb/${encodeURIComponent(releaseId)}` },
    onError: e => setFout(e instanceof Error ? e.message : 'Download verwijderen is mislukt.'),
  })
  const url = status.data?.fase === 'klaar' ? api.downloadStreamUrl(releaseId) : api.streamUrl(releaseId, wachtwoord || undefined)

  useEffect(() => {
    let actief = true
    void api.nzb(releaseId).then(info => { if (actief) setNzbBevatWachtwoord(info.wachtwoord) }).catch(() => {})
    return () => { actief = false }
  }, [releaseId])

  const kopieer = async () => {
    const volledig = `${location.origin}${url}`
    try { await navigator.clipboard.writeText(volledig); setFout('Stream-URL gekopieerd: ' + volledig) }
    catch { setFout(volledig) }
  }
  const videoFout = async () => {
    if (status.data?.fase === 'klaar') { setFout('De gedownloade video kan niet worden afgespeeld in deze browser.'); setLaden(false); return }
    try {
      const r = await fetch(url, { headers: { Range: 'bytes=0-0' } })
      const d = await r.json() as StreamMelding
      if (d.wachtwoordNodig) {
        setWachtwoordBron('stream')
        setFout(d.melding || 'Dit archief heeft een wachtwoord.')
        setWachtwoordInvoer('')
      } else {
        setFout(d.melding || 'Je browser kan dit formaat niet afspelen — gebruik Open in VLC.')
        setDownloadAanbieden(r.status === 409)
      }
    } catch { setFout('Je browser kan dit formaat niet afspelen — gebruik Open in VLC.') }
    setLaden(false)
  }
  const probeerWachtwoord = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    if (!wachtwoordInvoer.trim()) return
    const ww = wachtwoordInvoer
    setFout('')
    setLaden(true)
    setWachtwoord(ww)
    if (wachtwoordBron === 'download' || (status.data?.fase === 'fout' && status.data.wachtwoordNodig)) starten.mutate(ww)
    setWachtwoordBron(null)
  }
  const vraagWachtwoord = wachtwoordBron !== null || (status.data?.fase === 'fout' && status.data.wachtwoordNodig)
  const downloadLoopt = status.data && !['klaar', 'fout'].includes(status.data.fase)
  const downloadFout = status.data?.fase === 'fout' ? status.data.melding : null

  return (
    <div className={styles.pagina}>
      <button className={styles.terug} onClick={() => history.back()}>← Terug</button>
      <button className={styles.terug} onClick={() => void kopieer()}>Open in VLC · kopieer stream-URL</button>
      {nzbBevatWachtwoord && <p role="status">Deze NZB bevat een wachtwoord; de server probeert dat eerst automatisch.</p>}
      {laden && <p role="status">Laden…</p>}
      {downloadLoopt && <div className={styles.download} role="status">
        <span>{faseTekst(status.data?.fase ?? '')} {status.data?.procent ?? 0}%</span>
        <progress max={100} value={status.data?.procent ?? 0} />
      </div>}
      {fout && <p role="alert">{fout} {fout.includes('newsserver') && <a href="#/instellingen">Naar instellingen</a>}</p>}
      {downloadFout && !vraagWachtwoord && <p role="alert">{downloadFout}</p>}
      {vraagWachtwoord && <form className={styles.wachtwoord} onSubmit={probeerWachtwoord}>
        <label htmlFor="rar-wachtwoord">Dit archief heeft een wachtwoord. Vul het in om opnieuw te proberen.</label>
        <input id="rar-wachtwoord" type="password" autoComplete="current-password" value={wachtwoordInvoer}
          onChange={e => setWachtwoordInvoer(e.target.value)} autoFocus />
        <button type="submit" disabled={!wachtwoordInvoer.trim() || starten.isPending}>Afspelen</button>
      </form>}
      {status.data?.fase === 'fout' && !vraagWachtwoord && <button className={styles.actie} onClick={() => starten.mutate(wachtwoord || undefined)} disabled={starten.isPending}>Opnieuw proberen</button>}
      {downloadAanbieden && !downloadLoopt && status.data?.fase !== 'klaar' && <button className={styles.actie} onClick={() => starten.mutate(wachtwoord || undefined)} disabled={starten.isPending}>
        ⬇ Eerst downloaden, dan afspelen
      </button>}
      {status.data?.fase === 'klaar' && <button className={styles.verwijderen} onClick={() => verwijderen.mutate()} disabled={verwijderen.isPending}>🗑 Download verwijderen</button>}
      {status.data?.fase === 'fout' && <button className={styles.verwijderen} onClick={() => verwijderen.mutate()} disabled={verwijderen.isPending}>🗑 Download verwijderen</button>}
      <video key={url} className={styles.video} src={url} controls autoPlay onCanPlay={() => setLaden(false)} onError={() => void videoFout()} />
    </div>
  )
}
