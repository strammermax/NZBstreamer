import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, DownloadGeenRuimte } from '../../api/client'
import type { GeenRuimte, Ondertitel, StreamMelding } from '../../api/typen'
import { bewaarSpelerWeergave, leesSpelerWeergave, type SpelerWeergave } from './spelerWeergave'
import { bewaarOndertitelVoorkeur, leesOndertitelVoorkeur } from '../../onderdelen/voorkeuren'
import styles from './Speler.module.css'
import { UsenetBeschikbaarheid } from '../../onderdelen/UsenetBeschikbaarheid'

const faseTekst = (fase: string) => ({ wachten: 'Wachten…', downloaden: 'Downloaden…', herstellen: 'Herstellen…', uitpakken: 'Uitpakken…' }[fase] || fase)
const GEEN_ONDERTITELS: Ondertitel[] = []

export function Speler({ releaseId, standalone = false }: { releaseId: string; standalone?: boolean }) {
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
  const [weergave, setWeergave] = useState<SpelerWeergave>(leesSpelerWeergave)
  const [popupOpen, setPopupOpen] = useState(() => leesSpelerWeergave() === 'popup')
  const [externTip, setExternTip] = useState(false)
  const [wachtwoordIngevoerd, setWachtwoordIngevoerd] = useState(false)
  const [ondertitelVoorkeur, setOndertitelVoorkeur] = useState(leesOndertitelVoorkeur)
  const [ondertitelKeuze, setOndertitelKeuze] = useState('uit')
  const popupSluitKnop = useRef<HTMLButtonElement>(null)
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
  const ondertitelQuery = useQuery({ queryKey: ['ondertitels', releaseId], queryFn: () => api.ondertitels(releaseId), retry: false })
  const ondertitels: Ondertitel[] = Array.isArray(ondertitelQuery.data) ? ondertitelQuery.data : GEEN_ONDERTITELS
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

  useEffect(() => {
    let actief = true
    void api.nzb(releaseId).then(info => { if (actief) setNzbBevatWachtwoord(info.wachtwoord) }).catch(() => {})
    return () => { actief = false }
  }, [releaseId])

  useEffect(() => {
    const video = videoRef.current
    if (!video || ondertitels.length === 0) return
    const index = ondertitelVoorkeur.aan && ondertitelVoorkeur.taal !== 'uit'
      ? ondertitels.findIndex(ondertitel => ondertitel.taal === ondertitelVoorkeur.taal)
      : -1
    const keuze = index >= 0 ? String(index) : 'uit'
    setOndertitelKeuze(keuze)
    for (let i = 0; i < video.textTracks.length; i++) video.textTracks[i].mode = i === index ? 'showing' : 'disabled'
  }, [url, ondertitels, ondertitelVoorkeur.aan, ondertitelVoorkeur.taal])

  const kiesOndertitel = (keuze: string) => {
    setOndertitelKeuze(keuze)
    const index = keuze === 'uit' ? -1 : Number(keuze)
    const video = videoRef.current
    if (video) for (let i = 0; i < video.textTracks.length; i++) video.textTracks[i].mode = i === index ? 'showing' : 'disabled'
    const voorkeur = index < 0
      ? { aan: false, taal: 'uit' as const }
      : { aan: true, taal: ondertitels[index]?.taal === 'nl' ? 'nl' as const : 'en' as const }
    setOndertitelVoorkeur(voorkeur)
    bewaarOndertitelVoorkeur(voorkeur)
  }

  const kopieer = async () => {
    const volledig = new URL(api.streamUrl(releaseId), location.origin).toString()
    try { await navigator.clipboard.writeText(volledig); setFout('Gekopieerd') }
    catch { setFout('Kopiëren is niet beschikbaar in deze browser.') }
  }
  const kiesWeergave = (waarde: SpelerWeergave) => {
    setWeergave(waarde)
    bewaarSpelerWeergave(waarde)
    if (waarde === 'popup') { setPopupOpen(true); return }
    if (waarde === 'venster' || waarde === 'tabblad') {
      const adres = new URL(`/speler/${encodeURIComponent(releaseId)}`, location.origin).toString()
      window.open(adres, '_blank', waarde === 'venster' ? 'popup,width=1100,height=760' : undefined)
    }
    setPopupOpen(false)
  }
  const sluitPopup = () => {
    videoRef.current?.pause()
    setPopupOpen(false)
  }
  useEffect(() => { if (!popupOpen && weergave === 'popup') popupSluitKnop.current?.focus() }, [popupOpen, weergave])
  useEffect(() => {
    if (!popupOpen) return
    const escape = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.preventDefault(); sluitPopup() } }
    window.addEventListener('keydown', escape)
    return () => window.removeEventListener('keydown', escape)
  }, [popupOpen])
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
    setWachtwoordIngevoerd(true)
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

  const spelerInhoud = <>
      <button className={styles.terug} onClick={() => history.back()}>← Terug</button>
      <label className={styles.keuze}>Weergave <select aria-label="Weergave speler" value={weergave} onChange={e => kiesWeergave(e.target.value as SpelerWeergave)}>
        <option value="pagina">In de pagina</option><option value="popup">Pop-up</option><option value="venster">Nieuw venster</option><option value="tabblad">Nieuw tabblad</option>
      </select></label>
      <a className={styles.terug} href={`vlc://${new URL(api.streamUrl(releaseId), location.origin).toString()}`} onClick={() => { setExternTip(false); window.setTimeout(() => setExternTip(true), 1500) }}>Open in VLC</a>
      {navigator.userAgent.includes('Windows') && <a className={styles.terug} href={`potplayer://${new URL(api.streamUrl(releaseId), location.origin).toString()}`} onClick={() => { setExternTip(false); window.setTimeout(() => setExternTip(true), 1500) }}>Open in PotPlayer</a>}
      <button className={styles.terug} onClick={() => void kopieer()}>Kopieer streamadres</button>
      {externTip && <p role="status">Werkt de knop niet? Kopieer het adres en plak het in VLC → Media → Netwerkstream openen.</p>}
      {wachtwoordIngevoerd && <p role="status">Speel eerst kort af, dan werkt het adres ook in VLC.</p>}
      {nzbBevatWachtwoord && <p role="status">Deze NZB bevat een wachtwoord; de server probeert dat eerst automatisch.</p>}
      <UsenetBeschikbaarheid key={releaseId} nzbId={releaseId} />
      {ondertitels.length > 0 && <label className={styles.keuze}>Ondertitels <select aria-label="Ondertitels" value={ondertitelKeuze} onChange={e => kiesOndertitel(e.target.value)}>
        <option value="uit">Uit</option>
        {ondertitels.map((ondertitel, index) => <option key={`${ondertitel.bestand}-${index}`} value={String(index)}>{ondertitel.label}</option>)}
      </select></label>}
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
      {(!weergave || weergave !== 'popup' || popupOpen) && <video ref={videoRef} key={url} className={styles.video} src={url} controls autoPlay onCanPlay={() => { setLaden(false); if (wachtwoordIngevoerd) setWachtwoordIngevoerd(false) }} onError={() => void videoFout()}>
        {ondertitels.map((ondertitel, index) => <track key={`${ondertitel.bestand}-${index}`} kind="subtitles" src={api.ondertitelUrl(releaseId, ondertitel.bestand)} srcLang={ondertitel.taal ?? undefined} label={ondertitel.label} default={ondertitelKeuze === String(index)} />)}
      </video>}
  </>
  if (weergave === 'popup' && !popupOpen) return <div className={standalone ? styles.solo : styles.pagina}>
    <button ref={popupSluitKnop} className={styles.terug} onClick={() => setPopupOpen(true)}>Pop-up opnieuw openen</button>
    <button className={styles.terug} onClick={() => { setWeergave('pagina'); bewaarSpelerWeergave('pagina') }}>Terug naar speler in de pagina</button>
  </div>
  if (weergave === 'popup' && popupOpen) return <div className={styles.overlay} role="presentation" onMouseDown={e => { if (e.target === e.currentTarget) sluitPopup() }}><section className={styles.popup} role="dialog" aria-modal="true" aria-label="Videospeler"><button ref={popupSluitKnop} className={styles.terug} onClick={sluitPopup}>Sluiten</button>{spelerInhoud}</section></div>
  return <div className={standalone ? styles.solo : styles.pagina}>{spelerInhoud}</div>
}
