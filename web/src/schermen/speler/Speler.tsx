import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, DownloadGeenRuimte } from '../../api/client'
import type { GeenRuimte, StreamMelding } from '../../api/typen'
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
  const [geenRuimte, setGeenRuimte] = useState<GeenRuimte | null>(null)
  const [alternatiefBezig, setAlternatiefBezig] = useState(false)
  const [omgezet, setOmgezet] = useState(false)
  const [mp4Start, setMp4Start] = useState(0)
  const videoRef = useRef<HTMLVideoElement>(null)
  const downloadKey = ['download', releaseId] as const
  const status = useQuery({
    queryKey: downloadKey,
    queryFn: ({ signal }) => api.downloadStatus(releaseId, signal),
    retry: false,
    refetchInterval: q => q.state.data && !['klaar', 'fout'].includes(q.state.data.fase) ? 1500 : false,
  })
  const starten = useMutation({
    mutationFn: (ww?: string) => api.downloadStart(releaseId, ww),
    onSuccess: data => { cache.setQueryData(downloadKey, data); setFout(''); setGeenRuimte(null); setDownloadAanbieden(false) },
    onError: e => {
      if (e instanceof DownloadGeenRuimte) { setGeenRuimte(e.ruimte); setFout('') }
      else setFout(e instanceof Error ? e.message : 'Download starten is mislukt.')
    },
  })
  const verwijderen = useMutation({
    mutationFn: () => api.downloadVerwijderen(releaseId),
    onSuccess: () => { cache.setQueryData(downloadKey, null); window.location.hash = `/nzb/${encodeURIComponent(releaseId)}` },
    onError: e => setFout(e instanceof Error ? e.message : 'Download verwijderen is mislukt.'),
  })
  const gedownload = status.data?.fase === 'klaar'
  const bronUrl = api.streamUrl(releaseId, wachtwoord || undefined)
  const url = gedownload ? api.downloadStreamUrl(releaseId) : omgezet ? api.mp4Url(releaseId, wachtwoord || undefined, mp4Start) : bronUrl
  const vlcUrl = omgezet && !gedownload ? bronUrl : url

  useEffect(() => {
    let actief = true
    void api.nzb(releaseId).then(info => { if (actief) setNzbBevatWachtwoord(info.wachtwoord) }).catch(() => {})
    return () => { actief = false }
  }, [releaseId])

  const kopieer = async () => {
    const volledig = `${location.origin}${vlcUrl}`
    try { await navigator.clipboard.writeText(volledig); setFout('Stream-URL gekopieerd: ' + volledig) }
    catch { setFout(volledig) }
  }
  const videoFout = async () => {
    if (gedownload) { setFout('De gedownloade video kan niet worden afgespeeld in deze browser.'); setLaden(false); return }
    try {
      const r = await fetch(url, omgezet ? {} : { headers: { Range: 'bytes=0-0' } })
      if (!omgezet && r.ok) {
        await r.body?.cancel()
        setFout('')
        setOmgezet(true)
        setMp4Start(0)
      } else if (omgezet && r.ok) {
        await r.body?.cancel()
        setFout('De omgezette video kon niet worden afgespeeld — gebruik Open in VLC.')
      } else {
        const d = await r.json() as StreamMelding
        if (d.wachtwoordNodig) {
          setWachtwoordBron('stream')
          setFout(d.melding || 'Dit archief heeft een wachtwoord.')
          setWachtwoordInvoer('')
        } else if (r.status === 501) {
          setFout('ffmpeg ontbreekt op de server — gebruik Open in VLC.')
        } else {
          setFout(d.melding || 'Je browser kan dit formaat niet afspelen — gebruik Open in VLC.')
          setDownloadAanbieden(!omgezet && r.status === 409)
        }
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
    setOmgezet(false)
    setMp4Start(0)
    if (wachtwoordBron === 'download' || (status.data?.fase === 'fout' && status.data.wachtwoordNodig)) starten.mutate(ww)
    setWachtwoordBron(null)
  }
  const vraagWachtwoord = wachtwoordBron !== null || (status.data?.fase === 'fout' && status.data.wachtwoordNodig)
  const downloadLoopt = status.data && !['klaar', 'fout'].includes(status.data.fase)
  const downloadFout = status.data?.fase === 'fout' ? status.data.melding : null
  const neemAlternatief = async () => {
    if (!geenRuimte?.alternatief) return
    setAlternatiefBezig(true)
    setFout('')
    try {
      const nzb = await api.spotNzb(geenRuimte.alternatief.messageId)
      await api.downloadStart(nzb.id, wachtwoord || undefined)
      window.location.hash = `/afspelen/${encodeURIComponent(nzb.id)}`
    } catch (e) {
      if (e instanceof DownloadGeenRuimte) setGeenRuimte(e.ruimte)
      else setFout(e instanceof Error ? e.message : 'De kleinere versie starten is mislukt.')
    } finally { setAlternatiefBezig(false) }
  }
  const verspring = (seconden: number) => {
    const positie = videoRef.current?.currentTime ?? 0
    setMp4Start(Math.max(0, Math.floor(mp4Start + positie + seconden)))
    setLaden(true)
  }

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
      {geenRuimte && <section role="alert">
        <p>{geenRuimte.melding} Vrij: {(geenRuimte.vrij / 1024 ** 3).toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })} GB; nodig: {(geenRuimte.nodig / 1024 ** 3).toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })} GB.</p>
        {geenRuimte.alternatief
          ? <button className={styles.actie} onClick={() => void neemAlternatief()} disabled={alternatiefBezig}>{alternatiefBezig ? 'Kleinere versie ophalen…' : `Neem ${geenRuimte.alternatief.titel} (${(geenRuimte.alternatief.grootte / 1024 ** 3).toLocaleString('nl-NL', { maximumFractionDigits: 1 })} GB)`}</button>
          : <p>Er is geen kleinere versie die past. Maak ruimte vrij of kies een andere film.</p>}
      </section>}
      {downloadFout && !vraagWachtwoord && <p role="alert">{downloadFout}</p>}
      {omgezet && !gedownload && <>
        <p role="status">Omgezet voor de browser</p>
        <div className={styles.zoekknoppen} aria-label="Zoekpositie">
          <button onClick={() => verspring(-30)}>−30 s</button>
          <button onClick={() => verspring(30)}>+30 s</button>
          <button onClick={() => verspring(300)}>+5 min</button>
        </div>
      </>}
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
      <video ref={videoRef} key={url} className={styles.video} src={url} controls autoPlay onCanPlay={() => setLaden(false)} onError={() => void videoFout()} />
    </div>
  )
}
