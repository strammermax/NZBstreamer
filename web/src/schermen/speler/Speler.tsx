import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiFout, DownloadGeenRuimte } from '../../api/client'
import type { GeenRuimte, GevondenOndertitel, NzbInfo, Ondertitel, StreamMelding } from '../../api/typen'
import type { SpelerContext } from '../../onderdelen/route'
import { bewaarSpelerWeergave, leesSpelerWeergave, type SpelerWeergave } from './spelerWeergave'
import { bewaarOndertitelVoorkeur, leesOndertitelVoorkeur, type OndertitelVoorkeur } from '../../onderdelen/voorkeuren'
import { bouwOndertitelZoekvraag } from './onlineOndertitelZoekvraag'
import { useDialoogFocus } from '../../onderdelen/useDialoogFocus'
import styles from './Speler.module.css'
import { UsenetBeschikbaarheid } from '../../onderdelen/UsenetBeschikbaarheid'

const faseTekst = (fase: string) => ({ wachten: 'Wachten…', downloaden: 'Downloaden…', herstellen: 'Herstellen…', uitpakken: 'Uitpakken…' }[fase] || fase)
const GEEN_ONDERTITELS: Ondertitel[] = []

export function Speler({ releaseId, standalone = false, context, bestand }: { releaseId: string; standalone?: boolean; context?: SpelerContext; bestand?: string }) {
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
  const [nzbInfo, setNzbInfo] = useState<NzbInfo | null>(null)
  const [onlineResultaten, setOnlineResultaten] = useState<GevondenOndertitel[]>([])
  const [onlineGeselecteerd, setOnlineGeselecteerd] = useState<GevondenOndertitel | null>(null)
  const [onlineActief, setOnlineActief] = useState(false)
  const [onlineFout, setOnlineFout] = useState('')
  const popupSluitKnop = useRef<HTMLButtonElement>(null)
  const popupDialoog = useRef<HTMLElement | null>(null)
  const laatsteOndertitel = useRef<number | null>(null)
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
  const pluginLijst = useQuery({ queryKey: ['plugins'], queryFn: api.plugins, retry: false, refetchOnWindowFocus: false })
  const onlinePlugin = Array.isArray(pluginLijst.data) && pluginLijst.data.some(plugin => plugin.id === 'ondertitels')
  const onlineZoeken = useMutation({
    mutationFn: async () => {
      const vraag = bouwOndertitelZoekvraag(context ?? {}, nzbInfo)
      try { vraag.hash = (await api.movieHash(releaseId)).hash } catch { /* Zoeken kan ook zonder moviehash. */ }
      return api.onlineOndertitels(vraag)
    },
    onSuccess: resultaten => {
      const top = resultaten.slice(0, 10)
      setOnlineResultaten(top)
      setOnlineGeselecteerd(top[0] ?? null)
      setOnlineActief(top.length > 0)
      setOnlineFout('')
    },
    onError: error => {
      const status = error instanceof ApiFout ? error.status : 0
      setOnlineFout(status === 503 ? 'Ondertitelplugin niet actief of API-sleutel ontbreekt.' : status === 429 ? 'Daglimiet bereikt.' : error instanceof Error ? error.message : 'Online ondertitels zoeken is mislukt.')
      setOnlineResultaten([])
      setOnlineGeselecteerd(null)
      setOnlineActief(false)
    },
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
  const bronUrl = api.streamUrl(releaseId, wachtwoord || undefined, bestand)
  const url = gedownload ? api.downloadStreamUrl(releaseId) : omgezet ? api.mp4Url(releaseId, wachtwoord || undefined, mp4Start, bestand) : bronUrl

  useEffect(() => {
    let actief = true
    void api.nzb(releaseId).then(info => { if (actief) { setNzbInfo(info); setNzbBevatWachtwoord(info.wachtwoord) } }).catch(() => {})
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
    if (index >= 0) laatsteOndertitel.current = index
  }, [url, ondertitels, ondertitelVoorkeur.aan, ondertitelVoorkeur.taal])

  useEffect(() => {
    const video = videoRef.current
    if (!video) return
    const releaseIndex = ondertitelKeuze === 'uit' ? -1 : Number(ondertitelKeuze)
    for (let i = 0; i < video.textTracks.length; i++) {
      video.textTracks[i].mode = i < ondertitels.length
        ? i === releaseIndex ? 'showing' : 'disabled'
        : i === ondertitels.length && onlineActief ? 'showing' : 'disabled'
    }
  }, [url, ondertitels, ondertitelKeuze, onlineGeselecteerd, onlineActief])

  const kiesOndertitel = useCallback((keuze: string) => {
    setOndertitelKeuze(keuze)
    setOnlineActief(false)
    const index = keuze === 'uit' ? -1 : Number(keuze)
    if (index >= 0) laatsteOndertitel.current = index
    if (index < 0) {
      const voorkeur = { aan: false, taal: 'uit' as const }
      setOndertitelVoorkeur(voorkeur)
      bewaarOndertitelVoorkeur(voorkeur)
      return
    }
    const taal = ondertitels[index]?.taal
    if (taal === 'nl' || taal === 'en') {
      const voorkeur: OndertitelVoorkeur = { aan: true, taal }
      setOndertitelVoorkeur(voorkeur)
      bewaarOndertitelVoorkeur(voorkeur)
    }
  }, [ondertitels])

  const kopieer = async () => {
    const volledig = new URL(api.streamUrl(releaseId, undefined, bestand), location.origin).toString()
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
  const sluitPopup = useCallback(() => {
    videoRef.current?.pause()
    setPopupOpen(false)
  }, [])
  useDialoogFocus(popupDialoog, sluitPopup)
  useEffect(() => { if (!popupOpen && weergave === 'popup') popupSluitKnop.current?.focus() }, [popupOpen, weergave])
  useEffect(() => {
    if (!popupOpen) return
    const escape = (event: KeyboardEvent) => { if (event.key === 'Escape') { event.preventDefault(); sluitPopup() } }
    window.addEventListener('keydown', escape)
    return () => window.removeEventListener('keydown', escape)
  }, [popupOpen, sluitPopup])
  useEffect(() => {
    const toets = (e: KeyboardEvent) => {
      if ((e.target as HTMLElement)?.closest?.('input, textarea, select, [contenteditable="true"]')) return
      const video = videoRef.current
      if (!video) return
      const key = e.key.toLowerCase()
      if (key === ' ' || key === 'k') {
        e.preventDefault()
        if (video.paused) void video.play().catch(() => {})
        else video.pause()
      } else if (e.key === 'ArrowLeft' || key === 'j' || e.key === 'ArrowRight' || key === 'l') {
        e.preventDefault()
        video.currentTime = Math.max(0, video.currentTime + (e.key === 'ArrowLeft' ? -10 : key === 'j' ? -30 : e.key === 'ArrowRight' ? 10 : 30))
      } else if (e.key === 'ArrowUp' || e.key === 'ArrowDown') {
        e.preventDefault()
        video.volume = Math.max(0, Math.min(1, video.volume + (e.key === 'ArrowUp' ? .05 : -.05)))
      } else if (key === 'm') video.muted = !video.muted
      else if (key === 'f') {
        e.preventDefault()
        if (document.fullscreenElement) void document.exitFullscreen().catch(() => {})
        else void video.requestFullscreen?.().catch(() => {})
      } else if (key === 'c') {
        e.preventDefault()
        if (onlineGeselecteerd) {
          if (!onlineActief) setOndertitelKeuze('uit')
          setOnlineActief(actief => !actief)
        } else if (ondertitels.length) {
          const huidig = ondertitelKeuze === 'uit' ? -1 : Number(ondertitelKeuze)
          const volgend = huidig >= 0 ? -1 : (laatsteOndertitel.current ?? 0)
          kiesOndertitel(volgend < 0 ? 'uit' : String(volgend))
        }
      }
    }
    window.addEventListener('keydown', toets)
    return () => window.removeEventListener('keydown', toets)
  }, [onlineActief, onlineGeselecteerd, ondertitelKeuze, ondertitels, kiesOndertitel])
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
      <a className={styles.terug} href={`vlc://${new URL(api.streamUrl(releaseId, wachtwoord || undefined, bestand), location.origin).toString()}`} onClick={() => { setExternTip(false); window.setTimeout(() => setExternTip(true), 1500) }}>Open in VLC</a>
      {navigator.userAgent.includes('Windows') && <a className={styles.terug} href={`potplayer://${new URL(api.streamUrl(releaseId, wachtwoord || undefined, bestand), location.origin).toString()}`} onClick={() => { setExternTip(false); window.setTimeout(() => setExternTip(true), 1500) }}>Open in PotPlayer</a>}
      <button className={styles.terug} onClick={() => void kopieer()}>Kopieer streamadres</button>
      {externTip && <p role="status">Werkt de knop niet? Kopieer het adres en plak het in VLC → Media → Netwerkstream openen.</p>}
      {wachtwoordIngevoerd && <p role="status">Speel eerst kort af, dan werkt het adres ook in VLC.</p>}
      {nzbBevatWachtwoord && <p role="status">Deze NZB bevat een wachtwoord; de server probeert dat eerst automatisch.</p>}
      <UsenetBeschikbaarheid key={releaseId} nzbId={releaseId} />
      {(ondertitels.length > 0 || onlinePlugin) && <section className={styles.ondertitels} aria-label="Ondertitels">
        {ondertitels.length > 0 && <label className={styles.keuze}>Ondertitels uit release <select aria-label="Ondertitels" value={ondertitelKeuze} onChange={e => kiesOndertitel(e.target.value)}>
          <option value="uit">Uit</option>
          {ondertitels.map((ondertitel, index) => <option key={`${ondertitel.bestand}-${index}`} value={String(index)}>{ondertitel.label}</option>)}
        </select></label>}
        {onlinePlugin && <button type="button" onClick={() => { setOnlineFout(''); onlineZoeken.mutate() }} disabled={onlineZoeken.isPending}>
          {onlineZoeken.isPending ? 'Online zoeken…' : 'Online zoeken'}
        </button>}
        {onlineFout && <p role="alert">{onlineFout} {onlineFout.startsWith('Ondertitelplugin') && <a href="#/plugins">Naar plugins</a>}</p>}
        {onlineResultaten.length > 0 && <ul className={styles.onlineResultaten} aria-label="Online ondertitelresultaten">
          {onlineResultaten.map((resultaat, index) => <li key={resultaat.id}>
            <button type="button" aria-pressed={onlineGeselecteerd?.id === resultaat.id} onClick={() => { setOnlineGeselecteerd(resultaat); setOnlineActief(true) }}>
              {resultaat.taal} · {resultaat.naam} · {resultaat.downloads.toLocaleString('nl-NL')} downloads
            </button>
            {resultaat.hashKlopt && <span>past precies</span>}{resultaat.slechthorend && <span>SDH</span>}
            {index === 0 && <span>Beste match</span>}
          </li>)}
        </ul>}
      </section>}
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
        {onlineGeselecteerd && <track key={`online-${onlineGeselecteerd.id}`} kind="subtitles" src={api.onlineOndertitelUrl(onlineGeselecteerd.id)} srcLang={onlineGeselecteerd.taal} label={`${onlineGeselecteerd.taal} · ${onlineGeselecteerd.naam}`} default={onlineActief} />}
      </video>}
  </>
  if (weergave === 'popup' && !popupOpen) return <div className={standalone ? styles.solo : styles.pagina}>
    <button ref={popupSluitKnop} className={styles.terug} onClick={() => setPopupOpen(true)}>Pop-up opnieuw openen</button>
    <button className={styles.terug} onClick={() => { setWeergave('pagina'); bewaarSpelerWeergave('pagina') }}>Terug naar speler in de pagina</button>
  </div>
  if (weergave === 'popup' && popupOpen) return <div className={styles.overlay} role="presentation" onMouseDown={e => { if (e.target === e.currentTarget) sluitPopup() }}><section ref={popupDialoog} className={styles.popup} role="dialog" aria-modal="true" aria-label="Videospeler" tabIndex={-1}><button ref={popupSluitKnop} className={styles.terug} onClick={sluitPopup}>Sluiten</button>{spelerInhoud}</section></div>
  return <div className={standalone ? styles.solo : styles.pagina}>{spelerInhoud}</div>
}
