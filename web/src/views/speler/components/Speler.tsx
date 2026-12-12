import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Dropdown } from 'react-bootstrap'
import { externeSpelers, useSpelerKeuze, systeem, type ExterneSpeler } from './externeSpelers'
import { haal } from '../../../api/client'
import { streamSleutel, type Aanmelding } from '../../../onderdelen/aanmelding'
import { api, ApiFout, DownloadGeenRuimte } from '../../../api/client'
import type { GeenRuimte, GevondenOndertitel, NzbInfo, Ondertitel, StreamMelding } from '../../../api/typen'
import type { SpelerContext } from '../../../onderdelen/route'
import { Voorbereiden } from './Voorbereiden'
import { verschuifOndertitels } from './verschuifOndertitels'
import { leesVensterMaten } from './vensterMaat'
import { bewaarOndertitelVoorkeur, leesOndertitelVoorkeur, type OndertitelVoorkeur } from '../../../onderdelen/voorkeuren'
import { bouwOndertitelZoekvraag } from './onlineOndertitelZoekvraag'
import styles from './Speler.module.css'
import { UsenetBeschikbaarheid } from '../../../onderdelen/UsenetBeschikbaarheid'
import { usePluginVoorkeuren } from '../../../onderdelen/pluginVoorkeuren'

const GEEN_ONDERTITELS: Ondertitel[] = []

export function Speler({ releaseId, standalone = false, context, bestand, poster, naam }: { releaseId: string; standalone?: boolean; poster?: string; naam?: string; context?: SpelerContext; bestand?: string }) {
  const cache = useQueryClient()
  const [vensterMaten] = useState(leesVensterMaten)
  const [laden, setLaden] = useState(true)
  const [trailerActief, setTrailerActief] = useState(false)
  const [fout, setFout] = useState('')
  const [wachtwoordInvoer, setWachtwoordInvoer] = useState('')
  const [wachtwoord, setWachtwoord] = useState('')
  const [wachtwoordBron, setWachtwoordBron] = useState<'stream' | 'download' | null>(null)
  const [nzbBevatWachtwoord, setNzbBevatWachtwoord] = useState(false)
  const [reden, setReden] = useState('')
  const [geenRuimte, setGeenRuimte] = useState<GeenRuimte | null>(null)
  const [alternatiefBezig, setAlternatiefBezig] = useState(false)
  const [externTip, setExternTip] = useState(false)
  const [wachtwoordIngevoerd, setWachtwoordIngevoerd] = useState(false)
  const [ondertitelVoorkeur, setOndertitelVoorkeur] = useState(leesOndertitelVoorkeur)
  const [ondertitelKeuze, setOndertitelKeuze] = useState('uit')
  const [nzbInfo, setNzbInfo] = useState<NzbInfo | null>(null)
  const [onlineResultaten, setOnlineResultaten] = useState<GevondenOndertitel[]>([])
  const [onlineGeselecteerd, setOnlineGeselecteerd] = useState<GevondenOndertitel | null>(null)
  const [onlineActief, setOnlineActief] = useState(false)
  const [onlineFout, setOnlineFout] = useState('')
  const laatsteOndertitel = useRef<string | null>(null)
  const [omgezet, setOmgezet] = useState(false)
  const [mp4Start, setMp4Start] = useState(0)
  const videoRef = useRef<HTMLVideoElement>(null)
  const { keuze: spelerKeuze } = useSpelerKeuze()
  const downloadKey = ['download', releaseId] as const
  const status = useQuery({
    queryKey: downloadKey,
    queryFn: ({ signal }) => api.downloadStatus(releaseId, signal),
    retry: false,
    refetchInterval: q => q.state.data && !['klaar', 'fout'].includes(q.state.data.fase) ? 1500 : false,
  })
  const ondertitelQuery = useQuery({ queryKey: ['ondertitels', releaseId], queryFn: () => api.ondertitels(releaseId), retry: false })
  const refetchOndertitels = ondertitelQuery.refetch
  const ondertitels: Ondertitel[] = Array.isArray(ondertitelQuery.data) ? ondertitelQuery.data : GEEN_ONDERTITELS
  const pluginLijst = useQuery({ queryKey: ['plugins'], queryFn: api.plugins, retry: false, refetchOnWindowFocus: false })
  const trailerVoorkeur = usePluginVoorkeuren('trailer')
  const ondertitelPluginVoorkeur = usePluginVoorkeuren('ondertitels')
  const onlinePlugin = Array.isArray(pluginLijst.data) && pluginLijst.data.some(plugin => plugin.id === 'ondertitels')
  const trailerPlugin = Array.isArray(pluginLijst.data) && pluginLijst.data.some(plugin => plugin.id === 'trailer') && trailerVoorkeur.data?.waarden.tonen !== false
  const onlineZoeken = useMutation({
    mutationFn: async () => {
      const vraag = bouwOndertitelZoekvraag(context ?? {}, nzbInfo)
      const talen = ondertitelPluginVoorkeur.data?.waarden.talen
      if (typeof talen === 'string' && talen.trim()) vraag.talen = talen.trim()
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
    onSuccess: data => { cache.setQueryData(downloadKey, data); setFout(''); setGeenRuimte(null) },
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
  useEffect(() => { if (gedownload) void refetchOndertitels() }, [gedownload, refetchOndertitels])
  const bronUrl = api.streamUrl(releaseId, wachtwoord || undefined, bestand)
  // Bij een gekozen aflevering niet zomaar de standaardvideo van het pakket spelen.
  const uitgepakt = useQuery({ queryKey: ['download-bestanden', releaseId], queryFn: () => api.downloadBestanden(releaseId), enabled: gedownload && Boolean(bestand), retry: false })
  const gekozen = uitgepakt.data?.find((b) => b.naam.toLowerCase() === bestand?.split(/[\\/]/).pop()?.toLowerCase())
  const downloadUrl = !bestand ? api.downloadStreamUrl(releaseId) : gekozen ? api.downloadBestandUrl(releaseId, gekozen.nr) : uitgepakt.isPending ? '' : api.downloadStreamUrl(releaseId)
  const url = gedownload ? downloadUrl : omgezet ? api.mp4Url(releaseId, wachtwoord || undefined, mp4Start, bestand) : bronUrl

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
    const keuze = index >= 0 ? ondertitels[index].id : 'uit'
    setOndertitelKeuze(keuze)
    if (index >= 0) laatsteOndertitel.current = keuze
  }, [url, ondertitels, ondertitelVoorkeur.aan, ondertitelVoorkeur.taal])

  useEffect(() => {
    const video = videoRef.current
    if (!video) return
    const releaseIndex = ondertitelKeuze === 'uit' ? -1 : ondertitels.findIndex(ondertitel => ondertitel.id === ondertitelKeuze)
    for (let i = 0; i < video.textTracks.length; i++) {
      video.textTracks[i].mode = i < ondertitels.length
        ? i === releaseIndex ? 'showing' : 'disabled'
        : i === ondertitels.length && onlineActief ? 'showing' : 'disabled'
    }
  }, [url, ondertitels, ondertitelKeuze, onlineGeselecteerd, onlineActief])

  const kiesOndertitel = useCallback((keuze: string) => {
    setOndertitelKeuze(keuze)
    setOnlineActief(false)
    const index = keuze === 'uit' ? -1 : ondertitels.findIndex(ondertitel => ondertitel.id === keuze)
    if (index >= 0) laatsteOndertitel.current = keuze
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

  const openLos = (venster: boolean) => {
    const adres = `${location.origin}${location.pathname}#/speler/${encodeURIComponent(releaseId)}${bestand ? `?bestand=${encodeURIComponent(bestand)}` : ''}`
    videoRef.current?.pause()
    window.open(adres, '_blank', venster ? 'popup,width=1100,height=760' : undefined)
  }
  const sluit = useCallback(() => {
    if (standalone) window.close()
    else history.back()
  }, [standalone])
  useEffect(() => {
    const escape = (event: KeyboardEvent) => { if (event.key === 'Escape' && !document.fullscreenElement) { event.preventDefault(); sluit() } }
    window.addEventListener('keydown', escape)
    return () => window.removeEventListener('keydown', escape)
  }, [sluit])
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
          const huidig = ondertitelKeuze === 'uit' ? -1 : ondertitels.findIndex(ondertitel => ondertitel.id === ondertitelKeuze)
          const eerder = laatsteOndertitel.current ? ondertitels.findIndex(ondertitel => ondertitel.id === laatsteOndertitel.current) : 0
          const volgend = huidig >= 0 ? -1 : Math.max(0, eerder)
          kiesOndertitel(volgend < 0 ? 'uit' : ondertitels[volgend].id)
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
          // Niet te streamen (gecomprimeerd, 7z, ZIP): meteen eerst downloaden, daarna speelt hij vanzelf.
          if (!omgezet && r.status === 409 && !status.data) { setReden(d.melding || ''); setFout(''); starten.mutate(wachtwoord || undefined) }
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

  const verschuiving = omgezet && !gedownload ? mp4Start : 0
  const extern = new URL(api.streamUrl(releaseId, wachtwoord || undefined, bestand), location.origin).toString()
  const toonTip = () => { setExternTip(false); window.setTimeout(() => setExternTip(true), 1500) }
  // VLC en andere spelers hebben je aanmelding niet; met accounts aan krijgt het adres een sleutel voor alleen deze video.
  const externAdres = async () => {
    const adres = new URL(extern)
    const aanmelding = await cache.fetchQuery({ queryKey: ['aanmelding'], queryFn: () => haal<Aanmelding>('/api/aanmelden/status') })
    if (aanmelding.accountsAan) {
      // Een nieuwe sleutel zou het bibliotheekbestand van deze video ongeldig maken.
      const inBibliotheek = await api.bibliotheek().then(items => items.some(i => i.nzbId === releaseId), () => false)
      if (inBibliotheek) throw new Error('Deze video staat in de bibliotheek; speel hem af via je mediaspeler.')
      adres.searchParams.set('sleutel', (await streamSleutel(releaseId)).sleutel)
    }
    return adres.toString()
  }
  const metAdres = (doe: (adres: string) => void | Promise<void>) => void externAdres().then(doe).catch((e: unknown) => setFout(e instanceof Error ? e.message : 'Het streamadres maken is mislukt.'))
  const op = systeem()
  const spelers = externeSpelers(spelerKeuze, op).filter(s => s.zichtbaar)
  const openIn = (speler: ExterneSpeler) => {
    // De film gaat verder in de andere speler, dus hier pauzeren.
    videoRef.current?.pause()
    metAdres(adres => {
    const app = speler.link(adres, op)
    if (app) { window.location.href = app; return }
    const link = document.createElement('a')
    const regel = (tekst: string) => tekst.replace(/[\r\n]+/g, ' ')
    const stream = new URL(adres)
    const geselecteerd = ondertitelKeuze === 'uit' ? null : ondertitels.find(ondertitel => ondertitel.id === ondertitelKeuze)
    const ondertitelUrl = geselecteerd ? new URL(geselecteerd.url, location.origin) : null
    if (ondertitelUrl) {
      for (const naam of ['sleutel', 'wachtwoord']) {
        const waarde = stream.searchParams.get(naam)
        if (waarde) ondertitelUrl.searchParams.set(naam, waarde)
      }
    }
    const regels = ['#EXTM3U', `#EXTINF:-1,${regel(titel)}`]
    if (ondertitelUrl) regels.push(`#EXTVLCOPT:sub-file=${ondertitelUrl}`)
    regels.push(adres, '')
    link.href = URL.createObjectURL(new Blob([regels.join('\n')], { type: 'audio/x-mpegurl' }))
    link.download = `${regel(titel).replace(/[\\/:*?"<>|]+/g, ' ').trim().slice(0, 120) || 'video'}.m3u`
    link.click()
    window.setTimeout(() => URL.revokeObjectURL(link.href), 1000)
    toonTip()
  })
  }
  const kopieer = () => metAdres(async adres => {
    try { await navigator.clipboard.writeText(adres); setFout('Gekopieerd') }
    catch { setFout('Kopiëren is niet beschikbaar in deze browser.') }
  })
  const gb = (bytes: number) => (bytes / 1024 ** 3).toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })
  const titel = naam ? naam : context?.titel ? `${context.titel}${context.jaar ? ` (${context.jaar})` : ''}` : nzbInfo?.bestanden[0]?.naam ?? 'Afspelen'
  const bezig = Boolean(downloadLoopt) || starten.isPending
  const klem = vraagWachtwoord || Boolean(geenRuimte) || status.data?.fase === 'fout'
  const mislukt = status.data?.fase === 'fout' && !vraagWachtwoord
  const voorbereiden = trailerActief || !gedownload && (bezig || klem || laden || Boolean(fout && fout !== 'Gekopieerd'))
  // Tijdens downloaden of een vraag bestaat er nog niets om af te spelen.
  const geenVideo = !gedownload && (bezig || klem || Boolean(reden && !status.data))
  const spelerMaat = vensterMaten.speler === 100 ? undefined : {
    inset: '50% auto auto 50%', width: `${vensterMaten.speler}vw`, height: `${vensterMaten.speler}vh`,
    transform: 'translate(-50%, -50%)', borderRadius: '12px',
  }

  return <div className={styles.scherm} style={spelerMaat} data-bs-theme="dark" role="dialog" aria-modal="true" aria-label="Videospeler">
    <header className={styles.kop}>
      <span className={styles.titel}>{titel}</span>
      {ondertitels.length > 0 && <select className={styles.knop} aria-label="Ondertitels" value={ondertitelKeuze} onChange={e => kiesOndertitel(e.target.value)}>
        <option value="uit">CC · Uit</option>
        {ondertitels.map(ondertitel => <option key={ondertitel.id} value={ondertitel.id}>CC · {ondertitel.label}</option>)}
      </select>}
      {omgezet && !gedownload && <div className="btn-group btn-group-sm" aria-label="Zoekpositie" title="Omgezet voor de browser">
        <button className="btn btn-secondary" onClick={() => verspring(-30)}>−30 s</button>
        <button className="btn btn-secondary" onClick={() => verspring(30)}>+30 s</button>
        <button className="btn btn-secondary" onClick={() => verspring(300)}>+5 min</button>
      </div>}
      <Dropdown align="end">
        <Dropdown.Toggle as="button" className={styles.knop} aria-label="Meer opties">Meer</Dropdown.Toggle>
        <Dropdown.Menu>
          {spelers.map(speler => <Dropdown.Item key={speler.id} onClick={() => openIn(speler)}>{speler.id === 'm3u' ? speler.naam : `Open in ${speler.naam}`}</Dropdown.Item>)}
          <Dropdown.Item onClick={kopieer}>Kopieer streamadres</Dropdown.Item>
          {!standalone && <Dropdown.Item onClick={() => openLos(true)}>Nieuw venster</Dropdown.Item>}
          {!standalone && <Dropdown.Item onClick={() => openLos(false)}>Nieuw tabblad</Dropdown.Item>}
          {onlinePlugin && <Dropdown.Item onClick={() => { setOnlineFout(''); onlineZoeken.mutate() }} disabled={onlineZoeken.isPending}>{onlineZoeken.isPending ? 'Online zoeken…' : 'Ondertitels online zoeken'}</Dropdown.Item>}
          {(gedownload || status.data?.fase === 'fout' || downloadLoopt) && <Dropdown.Item className="text-danger" onClick={() => verwijderen.mutate()} disabled={verwijderen.isPending}>{downloadLoopt ? 'Download stoppen' : 'Download verwijderen'}</Dropdown.Item>}
        </Dropdown.Menu>
      </Dropdown>
      <button className={styles.knop} onClick={sluit}>✕ Sluiten</button>
    </header>

    {externTip && <p className={styles.melding} role="status">Open het gedownloade .m3u-bestand om de speler te starten. Lukt dat niet, kopieer dan het adres en plak het in VLC → Media → Netwerkstream openen.</p>}
    {fout === 'Gekopieerd' && <p className={styles.melding} role="status">Gekopieerd</p>}
    {onlineFout && <p className={styles.melding} role="alert">{onlineFout} {onlineFout.startsWith('Ondertitelplugin') && <a href="#/plugins">Naar plugins</a>}</p>}
    {onlineResultaten.length > 0 && <div className={`list-group ${styles.resultaten}`} aria-label="Online ondertitelresultaten">
      {onlineResultaten.map((resultaat, index) => <button key={resultaat.id} type="button" className={`list-group-item list-group-item-action py-1 ${onlineGeselecteerd?.id === resultaat.id ? 'active' : ''}`} aria-pressed={onlineGeselecteerd?.id === resultaat.id} onClick={() => { setOnlineGeselecteerd(resultaat); setOnlineActief(true) }}>
        {resultaat.taal} · {resultaat.naam} · {resultaat.downloads.toLocaleString('nl-NL')} downloads
        {resultaat.hashKlopt && <span className="badge bg-success ms-2">past precies</span>}{resultaat.slechthorend && <span className="badge bg-secondary ms-2">SDH</span>}
        {index === 0 && <span className="badge bg-primary ms-2">Beste match</span>}
      </button>)}
    </div>}

    <main className={styles.vlak}>
      {!geenVideo && !trailerActief && <video ref={videoRef} key={url} className={styles.video} src={url} controls autoPlay onCanPlay={() => { setLaden(false); if (wachtwoordIngevoerd) setWachtwoordIngevoerd(false) }} onError={() => void videoFout()}>
        {ondertitels.map(ondertitel => <track ref={verschuifOndertitels(verschuiving)} key={ondertitel.id} kind="subtitles" src={api.ondertitelUrl(releaseId, ondertitel)} srcLang={ondertitel.taal ?? undefined} label={ondertitel.label} default={ondertitelKeuze === ondertitel.id} />)}
        {onlineGeselecteerd && <track ref={verschuifOndertitels(verschuiving)} key={`online-${onlineGeselecteerd.id}`} kind="subtitles" src={api.onlineOndertitelUrl(onlineGeselecteerd.id)} srcLang={onlineGeselecteerd.taal} label={`${onlineGeselecteerd.taal} · ${onlineGeselecteerd.naam}`} default={onlineActief} />}
      </video>}

      {voorbereiden && <Voorbereiden titel={titel} poster={poster} status={status.data ?? null} reden={reden} laden={laden && !geenVideo} stil={mislukt || Boolean(fout && fout !== 'Gekopieerd')} releaseId={releaseId} tmdbId={context?.tmdb} trailersAan={trailerPlugin} onTrailerActief={setTrailerActief}>
        {vraagWachtwoord && <form onSubmit={probeerWachtwoord} className="mb-3">
          <label className="form-label" htmlFor="rar-wachtwoord">Dit archief heeft een wachtwoord. Vul het in om opnieuw te proberen.</label>
          <div className="input-group" style={{ maxWidth: '28rem' }}>
            <input id="rar-wachtwoord" className="form-control" type="password" autoComplete="current-password" value={wachtwoordInvoer}
              onChange={e => setWachtwoordInvoer(e.target.value)} autoFocus />
            <button type="submit" className="btn btn-success" disabled={!wachtwoordInvoer.trim() || starten.isPending}>Afspelen</button>
          </div>
        </form>}
        {fout && fout !== 'Gekopieerd' && <div className="alert alert-danger py-2" role="alert">{fout} {fout.includes('newsserver') && <a href="#/instellingen">Naar instellingen</a>}</div>}
        {downloadFout && !vraagWachtwoord && <div className="alert alert-danger py-2" role="alert">{downloadFout}</div>}
        {geenRuimte && <div className="alert alert-warning" role="alert">
          <p>{geenRuimte.melding} Vrij: {gb(geenRuimte.vrij)} GB; nodig: {gb(geenRuimte.nodig)} GB.</p>
          {geenRuimte.alternatief
            ? <button className="btn btn-sm btn-success" onClick={() => void neemAlternatief()} disabled={alternatiefBezig}>{alternatiefBezig ? 'Kleinere versie ophalen…' : `Neem ${geenRuimte.alternatief.titel} (${gb(geenRuimte.alternatief.grootte)} GB)`}</button>
            : <p className="mb-0">Er is geen kleinere versie die past. Maak ruimte vrij of kies een andere film.</p>}
        </div>}
        {status.data?.fase === 'fout' && !vraagWachtwoord && <button className="btn btn-primary mb-3" onClick={() => starten.mutate(wachtwoord || undefined)} disabled={starten.isPending}>Opnieuw proberen</button>}
        {nzbBevatWachtwoord && <p className="small">Deze NZB bevat een wachtwoord; de server probeert dat eerst automatisch.</p>}
        {mislukt && <UsenetBeschikbaarheid key={releaseId} nzbId={releaseId} />}
      </Voorbereiden>}
    </main>
  </div>
}
