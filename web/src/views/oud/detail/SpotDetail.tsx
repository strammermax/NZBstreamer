import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiFout } from '../../../api/client'
import { metadataBeschikbaar, metadataNietBeschikbaar } from '../../../api/metadataSessie'
import { UsenetBeschikbaarheid } from '../../../onderdelen/UsenetBeschikbaarheid'
import { BibliotheekKnop } from '../../../onderdelen/BibliotheekKnop'
import { grootte } from '../../../onderdelen/opmaak'
import { ga } from '../../../onderdelen/route'
import styles from './Detail.module.css'

const datum = (iso: string) => new Date(iso).toLocaleString('nl-NL', { dateStyle: 'medium', timeStyle: 'short' })
const subCategorie = (code: string) => ({ z0: 'Film', z1: 'Serie', z2: 'Boek', z3: 'Erotiek' })[code]
function BeschrijvingTekst({ tekst }: { tekst: string }) {
  return <>{tekst.split(/(https?:\/\/[^\s]+)/g).map((deel, i) =>
    /^https?:\/\//.test(deel) ? <a key={i} href={deel} target="_blank" rel="noopener noreferrer">{deel}</a> : deel)}</>
}
type Actie = 'afspelen' | 'nzb'
type BlokkadeDoel = { spotterId: string; poster: string; soort: 'spot' | 'reactie' }

export function SpotDetail({ id, groep, versies, melding }: { id: string; groep?: string; versies?: number; melding?: string }) {
  const spot = useQuery({ queryKey: ['spot', id], queryFn: () => api.spot(id), retry: false })
  if (spot.isPending) return <main className={styles.pagina} role="status">Spot laden…</main>
  if (spot.isError) return <main className={styles.pagina}><button onClick={() => history.back()}>← Terug</button><p role="alert">{spot.error.message || 'De spot kon niet worden geladen.'}</p></main>
  return <SpotDetailInhoud key={id} id={id} f={spot.data} groep={groep} versies={versies} melding={melding} />
}

function SpotDetailInhoud({ id, f, groep, versies, melding: routeMelding }: { id: string; f: import('../../../api/typen').SpotVolledig; groep?: string; versies?: number; melding?: string }) {
  const cache = useQueryClient()
  const metadata = useQuery({ queryKey: ['spot-info-detail', id], queryFn: async () => {
    try { return await api.spotsInfo([id]) }
    catch (error) { if (error instanceof ApiFout && error.status === 503) metadataNietBeschikbaar(); throw error }
  }, enabled: metadataBeschikbaar(), retry: false })
  const info = metadata.data?.find(result => result.messageId === id)?.info ?? null
  const [externeAfbeelding, zetExterneAfbeelding] = useState(false)
  const [afbeeldingFout, zetAfbeeldingFout] = useState(false)
  const [blokkadeDoel, zetBlokkadeDoel] = useState<BlokkadeDoel | null>(null)
  const [reden, zetReden] = useState('')
  const [blokkeerFout, zetBlokkeerFout] = useState('')
  const [waarschuwing, zetWaarschuwing] = useState(routeMelding ?? '')
  const [beschrijvingOpen, zetBeschrijvingOpen] = useState(false)
  const reacties = useQuery({ queryKey: ['spot-reacties', id], queryFn: () => api.spotReacties(id), retry: false })
  const sabInstellingen = useQuery({ queryKey: ['instellingen', 'sabnzbd'], queryFn: api.sabnzbdInstellingen, retry: false })
  const groepsVersies = useQuery({
    queryKey: ['spot-versies', groep],
    queryFn: () => api.spots({ groep, perPagina: Math.max(50, versies ?? 0) }),
    enabled: Boolean(groep && (versies ?? 0) > 1),
    retry: false,
  })
  const nzb = useMutation({
    mutationFn: (_actie: Actie) => api.spotNzb(id),
    onSuccess: (data, actie: Actie) => {
      const basis = `/${actie === 'afspelen' ? 'afspelen' : 'nzb'}/${encodeURIComponent(data.id)}`
      if (actie !== 'afspelen') { window.location.hash = basis; return }
      const params = new URLSearchParams()
      params.set('titel', info?.titel ?? f.titel)
      if (info?.jaar) params.set('jaar', String(info.jaar))
      if (info?.tmdbId) params.set('tmdb', String(info.tmdbId))
      if (info?.imdbId) params.set('imdb', info.imdbId)
      window.location.hash = `${basis}?${params}`
    },
    onMutate: () => zetWaarschuwing(''),
    onError: (error) => { if (error instanceof ApiFout && error.status === 422) { zetWaarschuwing(error.message); void cache.invalidateQueries({ queryKey: ['spots'] }) } },
  })
  const nzbDownload = useMutation({
    mutationFn: () => api.spotNzb(id),
    onSuccess: info => { window.location.href = api.nzbBestandUrl(info.id) },
  })
  const naarSab = useMutation({
    mutationFn: async () => {
      const info = await api.spotNzb(id)
      return api.sabnzbdNzbToevoegen(info.id)
    },
  })
  const blokkeren = useMutation({
    mutationFn: (doel: BlokkadeDoel) => api.spotterBlokkeren({ spotterId: doel.spotterId, poster: doel.poster, ...(reden.trim() ? { reden: reden.trim() } : {}) }),
    onSuccess: async (_data, doel) => {
      await cache.invalidateQueries({ queryKey: ['spots'] })
      if (doel.soort === 'spot') window.location.hash = '/'
      else await cache.invalidateQueries({ queryKey: ['spot-reacties', id] })
      zetBlokkadeDoel(null)
      zetReden('')
      zetBlokkeerFout('')
    },
    onError: error => zetBlokkeerFout(error instanceof Error ? error.message : 'Spotter blokkeren mislukt.'),
  })
  const intern = f.afbeelding.length > 0
  const afbeeldingSrc = intern ? api.spotAfbeeldingUrl(id, 400) : externeAfbeelding ? f.afbeeldingUrl : null
  const afbeeldingLink = intern ? api.spotAfbeeldingUrl(id) : f.afbeeldingUrl
  const website = (() => {
    if (!f.website) return null
    try { const url = new URL(f.website); return url.protocol === 'http:' || url.protocol === 'https:' ? url.href : null } catch { return null }
  })()
  const labels = f.subCats.map(subCategorie).filter((label): label is string => Boolean(label))
  const langeBeschrijving = (f.beschrijving?.length ?? 0) > 500
  const isVerborgenProgramma = nzb.error instanceof ApiFout && nzb.error.status === 422
  const vraagBlokkade = (doel: BlokkadeDoel) => { zetBlokkadeDoel(doel); zetReden(''); zetBlokkeerFout('') }
  const openVersie = (messageId: string) => {
    const params = new URLSearchParams({ groep: groep!, versies: String(versies) })
    ga(`/detail/${encodeURIComponent(messageId)}?${params}`)
  }

  return <main className={styles.pagina}>
    <header className={`${styles.kop} ${styles.spotKop}`} style={info?.achtergrond ? { backgroundImage: `linear-gradient(90deg, #0b1120 15%, #0b1120dd 70%, #0b1120aa), url("${info.achtergrond}")` } : undefined}>
      <button onClick={() => history.back()}>← Terug</button>
      <span className={styles.label}>{f.tag}</span>
      {f.geverifieerd && <span className={`${styles.label} ${styles.ok}`}>✓ Geverifieerd</span>}
      <h2>{info?.titel ?? f.titel}{info?.jaar ? <span className={styles.jaar}> ({info.jaar})</span> : null}</h2>
    </header>
    {info && <section className={styles.metaTmdb} aria-label="Filminformatie">
      {info.overzicht && <p>{info.overzicht}</p>}
      {info.genres.length > 0 && <p>Genres: {info.genres.join(', ')}</p>}
      {info.waardering != null && <span>★ {info.waardering.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}{info.stemmen != null ? ` · ${info.stemmen.toLocaleString('nl-NL')} stemmen` : ''}</span>}
      {info.trailer && <a href={info.trailer} target="_blank" rel="noopener noreferrer">▶ Trailer</a>}
      {info.imdbId && <a href={`https://www.imdb.com/title/${encodeURIComponent(info.imdbId)}/`} target="_blank" rel="noreferrer">IMDb ↗</a>}
    </section>}
    <section className={styles.spotMeta} aria-label="Spotgegevens">
      <a href={`#/?poster=${encodeURIComponent(f.poster)}`} onClick={e => { e.preventDefault(); ga(`/?poster=${encodeURIComponent(f.poster)}`) }}>Alle spots van {f.poster}</a>
      {f.spotterId && <small>Spotter-id: {f.spotterId}</small>}
      <span>📅 {datum(f.datum)}</span>
      <span>📦 {grootte(f.grootte)}</span>
      {labels.map((label, index) => <span className={styles.label} key={`${f.subCats[index]}-${index}`}>{label}</span>)}
      {website && <a href={website} target="_blank" rel="noopener noreferrer">Website ↗</a>}
      {f.spotterId && <button type="button" onClick={() => vraagBlokkade({ spotterId: f.spotterId!, poster: f.poster, soort: 'spot' })}>Blokkeer spotter</button>}
    </section>
    <section className={styles.spotActies} aria-label="Spotacties">
      <button className={styles.afspelen} onClick={() => nzb.mutate('afspelen')} disabled={!f.nzb.length || nzb.isPending}>{nzb.isPending ? 'NZB ophalen…' : '▶ Afspelen'}</button>
      <details className={styles.downloadKeuze}>
        <summary>Downloadmethode</summary>
        <div role="group" aria-label="Downloadmethode">
          <button type="button" onClick={() => nzb.mutate('nzb')} disabled={!f.nzb.length || nzb.isPending}>NZB-bestanden openen</button>
          <button type="button" onClick={() => nzbDownload.mutate()} disabled={!f.nzb.length || nzbDownload.isPending}>{nzbDownload.isPending ? 'NZB ophalen…' : 'NZB-bestand downloaden'}</button>
          {sabInstellingen.data?.sleutelIngesteld && <button type="button" onClick={() => naarSab.mutate()} disabled={!f.nzb.length || naarSab.isPending}>{naarSab.isPending ? 'NZB naar SABnzbd sturen…' : 'Naar SABnzbd sturen'}</button>}
        </div>
      </details>
      <UsenetBeschikbaarheid key={id} spotId={id} />
      <BibliotheekKnop key={`bibliotheek-${id}`} spotId={id} />
    </section>
    {nzb.isError && !isVerborgenProgramma && <p role="alert">{nzb.error.message || 'De NZB kon niet worden opgehaald.'}</p>}
    {naarSab.isError && <p role="alert">{naarSab.error instanceof Error ? naarSab.error.message : 'Versturen naar SABnzbd is mislukt.'}</p>}
    {naarSab.isSuccess && <p role="status">Verzonden naar SABnzbd: {naarSab.data.naam} · <a href="#/downloads">Wachtrij bekijken</a></p>}
    {nzbDownload.isError && <p role="alert">{nzbDownload.error instanceof Error ? nzbDownload.error.message : 'NZB downloaden is mislukt.'}</p>}
    {blokkadeDoel && <section className={styles.blok} aria-label="Bevestig blokkeren">
      <p>Alle spots en reacties van {blokkadeDoel.poster} ({blokkadeDoel.spotterId}) verbergen?</p>
      <label htmlFor="blokkeer-reden">Reden (optioneel)</label>
      <input id="blokkeer-reden" value={reden} onChange={e => zetReden(e.target.value)} />
      {blokkeerFout && <p role="alert">{blokkeerFout}</p>}
      <div className={styles.spotActies}>
        <button type="button" onClick={() => zetBlokkadeDoel(null)}>Annuleren</button>
        <button type="button" onClick={() => blokkeren.mutate(blokkadeDoel)} disabled={blokkeren.isPending}>{blokkeren.isPending ? 'Blokkeren…' : 'Bevestig blokkeren'}</button>
      </div>
    </section>}
    <div className={styles.spotInhoud}>
      <section className={styles.spotAfbeelding} aria-label="Spotafbeelding">
        {afbeeldingSrc && !afbeeldingFout && <a href={afbeeldingLink ?? undefined} target="_blank" rel="noopener noreferrer" title="Originele afbeelding openen">
          <img src={afbeeldingSrc} alt={`Afbeelding: ${f.titel}`} loading="lazy" width={f.afbeeldingBreedte ?? undefined} height={f.afbeeldingHoogte ?? undefined} onError={() => zetAfbeeldingFout(true)} />
        </a>}
        {(!afbeeldingSrc || afbeeldingFout) && <div className={styles.spotPlaatshouder} role="img" aria-label="Geen afbeelding beschikbaar">{f.titel.trim().charAt(0).toUpperCase() || '—'}</div>}
        {!intern && f.afbeeldingUrl && !externeAfbeelding && <button onClick={() => { zetAfbeeldingFout(false); zetExterneAfbeelding(true) }}>Externe afbeelding tonen</button>}
      </section>
      <section className={styles.spotBeschrijving}>
        <h3>Beschrijving</h3>
        <p id="spot-beschrijving-tekst" className={`${styles.spotBeschrijvingTekst} ${beschrijvingOpen ? styles.beschrijvingOpen : ''}`}><BeschrijvingTekst tekst={f.beschrijving || 'Geen beschrijving.'} /></p>
        {langeBeschrijving && <button type="button" aria-expanded={beschrijvingOpen} aria-controls="spot-beschrijving-tekst" onClick={() => zetBeschrijvingOpen(open => !open)}>{beschrijvingOpen ? 'Minder tonen' : 'Meer tonen'}</button>}
        {waarschuwing && <div className={styles.waarschuwingSpot} role="status"><p>{waarschuwing}</p><button type="button" onClick={() => { void cache.invalidateQueries({ queryKey: ['spots'] }); window.location.hash = '/' }}>Terug naar spotlijst</button></div>}
      </section>
    </div>
    {groep && (versies ?? 0) > 1 && <section className={styles.spotVersies} aria-label="Andere versies">
      <h3>Andere versies</h3>
      {groepsVersies.isPending && <p role="status">Versies laden…</p>}
      {groepsVersies.isError && <p role="alert">De versies konden niet worden geladen.</p>}
      {groepsVersies.data && <ul>{groepsVersies.data.spots.map(v => <li key={v.messageId}>
        {v.messageId === id ? <strong aria-current="true">{v.titel} — Huidige versie</strong> : <button type="button" onClick={() => openVersie(v.messageId)}>{v.titel}</button>}
        <span>{grootte(v.grootte)} · {datum(v.datum)}</span>
        {v.waardering != null && <span>★ {v.waardering.toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}</span>}
      </li>)}</ul>}
    </section>}
    <section className={styles.reacties} aria-label="Spotreacties">
      <h3>Reacties</h3>
      {reacties.isPending && <p role="status">Reacties laden…</p>}
      {reacties.isError && <p role="alert">Reacties konden niet worden geladen.</p>}
      {reacties.data?.length === 0 && <p className={styles.stil}>Nog geen reacties.</p>}
      {reacties.data && reacties.data.length > 0 && <ul>{reacties.data.map(r => <li className={styles.reactie} key={r.messageId}>
        <div className={styles.reactieKop}><strong>{r.poster}</strong><small>{datum(r.datum)}</small><span className={styles.ruimte} />
          {r.spotterId && <button type="button" onClick={() => vraagBlokkade({ spotterId: r.spotterId!, poster: r.poster, soort: 'reactie' })}>Blokkeer</button>}
        </div>
        <p className={styles.tekst}>{r.tekst || 'Reactietekst nog niet beschikbaar.'}</p>
      </li>)}</ul>}
    </section>
  </main>
}
