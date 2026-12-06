import { useEffect, useRef, useState } from 'react'
import { keepPreviousData, useInfiniteQuery, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiFout } from '../../api/client'
import type { Categorie, FilmInfo, Spot, SpotVraag, Zoekvraag } from '../../api/typen'
import { metadataBeschikbaar, metadataNietBeschikbaar } from '../../api/metadataSessie'
import { grootte } from '../../onderdelen/opmaak'
import { ga } from '../../onderdelen/route'
import { Zijbalk } from './Zijbalk'
import { onthoudLijst } from '../../onderdelen/lijst'
import styles from './Posters.module.css'
import { CATEGORIEEN } from './categorieen'
import { filteringActief, leesWeergave, zichtbareCategorie, toonSpot, schrijfWeergave, WEERGAVE_EVENT, type SpotWeergaveInstellingen } from './weergaveInstellingen'

let bewaard: Zoekvraag = {}
const mapping: Record<Categorie, { categorie: number; sub?: string }> = {
  beeld: { categorie: 0, sub: 'z0' }, series: { categorie: 0, sub: 'z1' }, boeken: { categorie: 0, sub: 'z2' },
  erotiek: { categorie: 0, sub: 'z3' }, muziek: { categorie: 1 }, spellen: { categorie: 2 }, applicaties: { categorie: 3 },
}
const relatief = (iso: string) => {
  const minuten = Math.max(0, Math.floor((Date.now() - Date.parse(iso)) / 60000))
  if (minuten < 1) return 'zojuist'
  if (minuten < 60) return `${minuten} min geleden`
  const uren = Math.floor(minuten / 60)
  if (uren < 24) return `${uren} uur geleden`
  const dagen = Math.floor(uren / 24)
  return dagen < 30 ? `${dagen} dagen geleden` : new Date(iso).toLocaleDateString('nl-NL')
}

async function openSpot(spot: Spot) {
  let id = spot.messageId
  let melding: string | undefined
  if (spot.groep && (spot.versies ?? 0) > 1) {
    try { id = (await api.spotBeste(spot.groep)).messageId }
    catch (error) { melding = error instanceof ApiFout && error.status === 404 ? error.message : error instanceof Error ? error.message : 'Er past geen versie bij de releasevoorkeur.' }
  }
  const params = new URLSearchParams()
  if (spot.groep) params.set('groep', spot.groep)
  if (spot.versies !== undefined) params.set('versies', String(spot.versies))
  if (melding) params.set('melding', melding)
  ga(`/detail/${encodeURIComponent(id)}${params.size ? `?${params}` : ''}`)
}

function Kaart({ spot, info, instellingen }: { spot: Spot; info: FilmInfo | null; instellingen: SpotWeergaveInstellingen }) {
  const [afbeeldingFout, zetAfbeeldingFout] = useState(false)
  const [tmdbFout, zetTmdbFout] = useState(false)
  const poster = info?.poster && !tmdbFout ? info.poster : null
  return <li className={styles.kaart}>
    {!afbeeldingFout
      ? <button className={styles.beeld} onClick={() => void openSpot(spot)} aria-label={`Open ${spot.titel}`}>
        <img src={poster ?? api.spotAfbeeldingUrl(spot.messageId, 200)} alt="" loading="lazy" onError={() => poster ? zetTmdbFout(true) : zetAfbeeldingFout(true)} />
      </button>
      : <button className={`${styles.beeld} ${styles.plaatshouder}`} onClick={() => void openSpot(spot)} aria-label={spot.titel}>{spot.titel.trim().charAt(0).toUpperCase() || '?'}</button>}
    {!afbeeldingFout && <a className={styles.origineel} href={poster ?? api.spotAfbeeldingUrl(spot.messageId)} target="_blank" rel="noopener noreferrer" title="Originele afbeelding openen" aria-label="Originele afbeelding openen">↗</a>}
    {instellingen.kaartvelden.grootte && <span className={styles.grootte}>{grootte(spot.grootte)}</span>}
    {(spot.versies ?? 0) > 1 && <span className={styles.versiesBadge}>{spot.versies} versies</span>}
    <div className={styles.onder}>
      {instellingen.kaartvelden.datum && <small className={styles.datum} title={new Date(spot.datum).toLocaleString('nl-NL')}>{relatief(spot.datum)}</small>}
      <button className={styles.titel} onClick={() => void openSpot(spot)}>{spot.titel}</button>
      <div className={styles.regel}>
        {instellingen.kaartvelden.afzender && <span className={styles.afzender}>{spot.poster || 'Onbekende afzender'}</span>}
        <span className={styles.kwaliteit}>{spot.tag}</span>
      </div>
      <div className={styles.spotStats}>
        {instellingen.kaartvelden.reacties && spot.reacties !== undefined && <span>💬 {spot.reacties}</span>}
        {instellingen.kaartvelden.imdb && (info?.waardering ?? spot.waardering) != null && <span>★ {(info?.waardering ?? spot.waardering)!.toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}</span>}
      </div>
    </div>
  </li>
}

function SpotRij({ spot, info, instellingen }: { spot: Spot; info: FilmInfo | null; instellingen: SpotWeergaveInstellingen }) {
  return <li className={styles.spotRij}>
    <button className={styles.titel} onClick={() => void openSpot(spot)}>{spot.titel}</button>
    {instellingen.kaartvelden.imdb && (info?.waardering ?? spot.waardering) != null && <span>IMDb ★ {(info?.waardering ?? spot.waardering)!.toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}</span>}
    {instellingen.kaartvelden.reacties && spot.reacties !== undefined && <span>💬 {spot.reacties}</span>}
    {instellingen.kaartvelden.grootte && <span>{grootte(spot.grootte)}</span>}
    {instellingen.kaartvelden.afzender && <span>{spot.poster || 'Onbekende afzender'}</span>}
    {instellingen.kaartvelden.datum && <time dateTime={spot.datum}>{relatief(spot.datum)}</time>}
  </li>
}

export function Posters({ poster: routePoster }: { poster?: string }) {
  const [vraag, zetVraag] = useState<Zoekvraag>(bewaard)
  const [zoek, zetZoek] = useState(vraag.tekst ?? '')
  const [q, zetQ] = useState(zoek)
  const zoekveld = useRef<HTMLInputElement>(null)
  const [weergave, zetWeergave] = useState<SpotWeergaveInstellingen>(leesWeergave)
  const [afzenderState, zetAfzenderState] = useState(() => ({ route: routePoster, value: routePoster ?? '' }))
  const afzender = afzenderState.route === routePoster ? afzenderState.value : routePoster ?? ''
  const zetAfzender = (value: string) => zetAfzenderState({ route: routePoster, value })
  const queryClient = useQueryClient()
  useEffect(() => { const timer = window.setTimeout(() => zetQ(zoek.trim()), 300); return () => window.clearTimeout(timer) }, [zoek])
  useEffect(() => {
    const wijzig = (event: Event) => zetWeergave((event as CustomEvent<SpotWeergaveInstellingen>).detail ?? leesWeergave())
    window.addEventListener(WEERGAVE_EVENT, wijzig)
    return () => window.removeEventListener(WEERGAVE_EVENT, wijzig)
  }, [])
  useEffect(() => {
    const toets = (event: KeyboardEvent) => {
      const doel = event.target instanceof HTMLElement ? event.target : null
      const typen = doel?.closest('input, textarea, select, [contenteditable="true"], [role="dialog"]')
      if (event.key === '/' && !typen) { event.preventDefault(); zoekveld.current?.focus(); return }
      if (event.key === 'Escape') {
        if (zoek) { event.preventDefault(); zetZoek(''); zoekveld.current?.blur() }
        else if (doel === zoekveld.current) { event.preventDefault(); zoekveld.current?.blur() }
      }
    }
    window.addEventListener('keydown', toets)
    return () => window.removeEventListener('keydown', toets)
  }, [zoek])
  const wijzig = (v: Zoekvraag) => { bewaard = v; zetVraag(v) }
  const categorieen = CATEGORIEEN.filter(c => zichtbareCategorie(c.id, weergave))
  const gekozenCategorie = categorieen.some(c => c.id === vraag.categorie) ? vraag.categorie : undefined
  const categorie = gekozenCategorie && gekozenCategorie !== 'nieuw' && gekozenCategorie !== 'laatste24' ? mapping[gekozenCategorie] : undefined
  const basis: Omit<SpotVraag, 'pagina'> = { ...(q ? { q } : {}), ...(categorie ? { categorie: categorie.categorie, ...(categorie.sub ? { sub: categorie.sub } : {}) } : {}), ...(afzender ? { poster: afzender } : {}), ...(weergave.gegroepeerd ? { gegroepeerd: true } : {}) }
  const lijst = useInfiniteQuery({ queryKey: ['spots', basis, weergave.perPagina], initialPageParam: 1, queryFn: ({ pageParam }) => api.spots({ ...basis, pagina: pageParam, perPagina: weergave.perPagina }), getNextPageParam: (last, pages) => pages.flatMap(p => p.spots).length < last.totaal ? pages.length + 1 : undefined, placeholderData: keepPreviousData })
  const sync = useQuery({ queryKey: ['spots-sync'], queryFn: api.spotsSyncStatus, refetchInterval: 5000 })
  const startSync = async () => { await api.spotsSyncStart(); await queryClient.invalidateQueries({ queryKey: ['spots-sync'] }) }
  const opgehaald = lijst.data?.pages.flatMap(p => p.spots) ?? []
  const spots = opgehaald.filter(spot => toonSpot(spot, weergave))
  const metadataPagina = useQueries({ queries: (lijst.data?.pages ?? []).map(page => {
    const ids = page.spots.map(spot => spot.messageId)
    return { queryKey: ['spots-info', ids], queryFn: async () => {
      try { return await api.spotsInfo(ids) }
      catch (error) { if (error instanceof ApiFout && error.status === 503) metadataNietBeschikbaar(); throw error }
    }, enabled: ids.length > 0 && metadataBeschikbaar(), retry: false }
  }) })
  const infoPerSpot = new Map(metadataPagina.flatMap(q => q.data ?? []).map(result => [result.messageId, result.info]))
  if (spots.length) onthoudLijst(spots.map(s => s.messageId))
  const totaal = lijst.data?.pages[0]?.totaal ?? 0
  const ongeveer = filteringActief(weergave)
  const laatst = sync.data?.laatsteRonde ? relatief(sync.data.laatsteRonde) : null
  const wisAfzender = () => { zetAfzender(''); window.location.hash = '/' }

  return <>
    <div className={styles.zoekbalk}>
      <input ref={zoekveld} className={styles.zoek} type="search" placeholder="Zoek op titel…" aria-label="Zoekterm" value={zoek} onChange={e => zetZoek(e.target.value)} />
      <label className={styles.samenvoegen}><input type="checkbox" checked={weergave.gegroepeerd} onChange={e => schrijfWeergave({ ...weergave, gegroepeerd: e.target.checked })} /> Versies samenvoegen</label>
    </div>
    <div className={styles.sync} role="status">
      <span>{sync.data?.bezig ? 'Bezig met ophalen…' : sync.data?.fout ? `Fout bij ophalen: ${sync.data.fout}` : laatst ? `Spots bijgewerkt ${laatst}` : 'Spotsynchronisatie nog niet uitgevoerd'}</span>
      <button onClick={() => void startSync()} disabled={sync.data?.bezig}>↻ Nu ophalen</button>
    </div>
    {afzender && <div className={styles.afzenderFilter}><span>Afzender: {afzender}</span><button type="button" aria-label="Afzenderfilter wissen" onClick={wisAfzender}>✕</button></div>}
    <div className={styles.indeling}>
      <Zijbalk vraag={gekozenCategorie === vraag.categorie ? vraag : { ...vraag, categorie: undefined }} wijzig={wijzig} categorieen={categorieen} />
      <section className={styles.rechts}>
        {totaal > 0 && <p className={styles.totaal}>{ongeveer ? 'ongeveer ' : ''}{totaal.toLocaleString('nl-NL')} spots</p>}
        {lijst.isPending && <p>Laden…</p>}
        {lijst.isError && <p role="alert">De spots konden niet geladen worden.</p>}
        {!lijst.isPending && !lijst.isError && totaal === 0 && <p>{afzender ? `Geen spots van ${afzender} gevonden.` : q || gekozenCategorie ? 'Niets gevonden.' : 'Nog geen spots — eerste keer ophalen duurt enkele minuten'}</p>}
        {!lijst.isPending && !lijst.isError && totaal > 0 && spots.length === 0 && <p>Geen zichtbare spots in deze resultaten.</p>}
      <ul aria-label="Spots" className={weergave.indeling === 'lijst' ? styles.lijstWeergave : styles.raster} onKeyDown={event => {
        if (event.key === 'Enter' && (event.target as HTMLElement).closest('li')) { event.preventDefault(); (event.target as HTMLElement).click(); return }
        if (!event.key.startsWith('Arrow')) return
        const huidig = event.target as HTMLElement
        const kaart = huidig.closest('li')
        if (!kaart) return
        const kaarten = [...(event.currentTarget.children as HTMLCollectionOf<HTMLElement>)]
        const huidigIndex = kaarten.indexOf(kaart as HTMLElement)
        const kandidaten = kaarten.map((item, index) => ({ index, knop: item.querySelector<HTMLElement>(':scope > button'), rect: item.getBoundingClientRect() })).filter(item => item.knop && item.index !== huidigIndex)
        const bron = kaart.getBoundingClientRect()
        const dx = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0
        const dy = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0
        const volgend = kandidaten.map(item => {
          const x = item.rect.left + item.rect.width / 2 - (bron.left + bron.width / 2)
          const y = item.rect.top + item.rect.height / 2 - (bron.top + bron.height / 2)
          const hoofdas = dx ? x * dx : y * dy
          const zijAs = dx ? Math.abs(y) : Math.abs(x)
          return { ...item, score: hoofdas > 0 ? hoofdas * 1000 + zijAs : Infinity }
        }).sort((a, b) => a.score - b.score)[0]
        if (volgend && Number.isFinite(volgend.score)) { event.preventDefault(); volgend.knop?.focus() }
      }}>{spots.map(spot => weergave.indeling === 'lijst'
          ? <SpotRij key={spot.messageId} spot={spot} info={infoPerSpot.get(spot.messageId) ?? null} instellingen={weergave} />
          : <Kaart key={spot.messageId} spot={spot} info={infoPerSpot.get(spot.messageId) ?? null} instellingen={weergave} />)}</ul>
        {lijst.hasNextPage && <button className={styles.meer} onClick={() => void lijst.fetchNextPage()} disabled={lijst.isFetchingNextPage}>{lijst.isFetchingNextPage ? 'Laden…' : 'Meer laden'}</button>}
      </section>
    </div>
  </>
}
