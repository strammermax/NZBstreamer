import { useEffect, useState } from 'react'
import { keepPreviousData, useInfiniteQuery, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiFout } from '../../api/client'
import type { Categorie, FilmInfo, Spot, SpotVraag, Zoekvraag } from '../../api/typen'
import { metadataBeschikbaar, metadataNietBeschikbaar } from '../../api/metadataSessie'
import { grootte } from '../../onderdelen/opmaak'
import { ga } from '../../onderdelen/route'
import { Zijbalk } from './Zijbalk'
import { onthoudLijst } from '../../onderdelen/lijst'
import styles from './Posters.module.css'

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

const GROEPEREN_SLEUTEL = 'nzbstreamer.spots.gegroepeerd'
const leesGroeperen = () => localStorage.getItem(GROEPEREN_SLEUTEL) !== 'false'
function Kaart({ spot, info }: { spot: Spot; info: FilmInfo | null }) {
  const [afbeeldingFout, zetAfbeeldingFout] = useState(false)
  const [tmdbFout, zetTmdbFout] = useState(false)
  const poster = info?.poster && !tmdbFout ? info.poster : null
  const open = async () => {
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
  return <li className={styles.kaart}>
    {!afbeeldingFout
      ? <button className={styles.beeld} onClick={() => void open()} aria-label={`Open ${spot.titel}`}>
        <img src={poster ?? api.spotAfbeeldingUrl(spot.messageId, 200)} alt="" loading="lazy" onError={() => poster ? zetTmdbFout(true) : zetAfbeeldingFout(true)} />
      </button>
      : <button className={`${styles.beeld} ${styles.plaatshouder}`} onClick={() => void open()} aria-label={spot.titel}>{spot.titel.trim().charAt(0).toUpperCase() || '?'}</button>}
    {!afbeeldingFout && <a className={styles.origineel} href={poster ?? api.spotAfbeeldingUrl(spot.messageId)} target="_blank" rel="noopener noreferrer" title="Originele afbeelding openen" aria-label="Originele afbeelding openen">↗</a>}
    <span className={styles.grootte}>{grootte(spot.grootte)}</span>
    {(spot.versies ?? 0) > 1 && <span className={styles.versiesBadge}>{spot.versies} versies</span>}
    <div className={styles.onder}>
      <small className={styles.datum} title={new Date(spot.datum).toLocaleString('nl-NL')}>{relatief(spot.datum)}</small>
      <button className={styles.titel} onClick={() => void open()}>{spot.titel}</button>
      <div className={styles.regel}>
        <span className={styles.afzender}>{spot.poster || 'Onbekende afzender'}</span>
        <span className={styles.kwaliteit}>{spot.tag}</span>
      </div>
      <div className={styles.spotStats}>
        {spot.reacties !== undefined && <span>💬 {spot.reacties}</span>}
        {spot.waardering != null && <span>★ {spot.waardering.toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}</span>}
      </div>
    </div>
  </li>
}

export function Posters({ poster: routePoster }: { poster?: string }) {
  const [vraag, zetVraag] = useState<Zoekvraag>(bewaard)
  const [zoek, zetZoek] = useState(vraag.tekst ?? '')
  const [q, zetQ] = useState(zoek)
  const [groeperen, zetGroeperen] = useState(leesGroeperen)
  const [afzenderState, zetAfzenderState] = useState(() => ({ route: routePoster, value: routePoster ?? '' }))
  const afzender = afzenderState.route === routePoster ? afzenderState.value : routePoster ?? ''
  const zetAfzender = (value: string) => zetAfzenderState({ route: routePoster, value })
  const queryClient = useQueryClient()
  useEffect(() => { const timer = window.setTimeout(() => zetQ(zoek.trim()), 300); return () => window.clearTimeout(timer) }, [zoek])
  useEffect(() => { localStorage.setItem(GROEPEREN_SLEUTEL, String(groeperen)) }, [groeperen])
  const wijzig = (v: Zoekvraag) => { bewaard = v; zetVraag(v) }
  const categorie = vraag.categorie && vraag.categorie !== 'nieuw' && vraag.categorie !== 'laatste24' ? mapping[vraag.categorie] : undefined
  const basis: Omit<SpotVraag, 'pagina'> = { ...(q ? { q } : {}), ...(categorie ? { categorie: categorie.categorie, ...(categorie.sub ? { sub: categorie.sub } : {}) } : {}), ...(afzender ? { poster: afzender } : {}), ...(groeperen ? { gegroepeerd: true } : {}) }
  const lijst = useInfiniteQuery({ queryKey: ['spots', basis], initialPageParam: 1, queryFn: ({ pageParam }) => api.spots({ ...basis, pagina: pageParam, perPagina: 50 }), getNextPageParam: (last, pages) => pages.flatMap(p => p.spots).length < last.totaal ? pages.length + 1 : undefined, placeholderData: keepPreviousData })
  const sync = useQuery({ queryKey: ['spots-sync'], queryFn: api.spotsSyncStatus, refetchInterval: 5000 })
  const startSync = async () => { await api.spotsSyncStart(); await queryClient.invalidateQueries({ queryKey: ['spots-sync'] }) }
  const spots = lijst.data?.pages.flatMap(p => p.spots) ?? []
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
  const laatst = sync.data?.laatsteRonde ? relatief(sync.data.laatsteRonde) : null
  const wisAfzender = () => { zetAfzender(''); window.location.hash = '/' }

  return <>
    <div className={styles.zoekbalk}>
      <input className={styles.zoek} type="search" placeholder="Zoek op titel…" aria-label="Zoekterm" value={zoek} onChange={e => zetZoek(e.target.value)} />
      <label className={styles.samenvoegen}><input type="checkbox" checked={groeperen} onChange={e => zetGroeperen(e.target.checked)} /> Versies samenvoegen</label>
    </div>
    <div className={styles.sync} role="status">
      <span>{sync.data?.bezig ? 'Bezig met ophalen…' : sync.data?.fout ? `Fout bij ophalen: ${sync.data.fout}` : laatst ? `Spots bijgewerkt ${laatst}` : 'Spotsynchronisatie nog niet uitgevoerd'}</span>
      <button onClick={() => void startSync()} disabled={sync.data?.bezig}>↻ Nu ophalen</button>
    </div>
    {afzender && <div className={styles.afzenderFilter}><span>Afzender: {afzender}</span><button type="button" aria-label="Afzenderfilter wissen" onClick={wisAfzender}>✕</button></div>}
    <div className={styles.indeling}>
      <Zijbalk vraag={vraag} wijzig={wijzig} />
      <section className={styles.rechts}>
        {totaal > 0 && <p className={styles.totaal}>{totaal.toLocaleString('nl-NL')} spots</p>}
        {lijst.isPending && <p>Laden…</p>}
        {lijst.isError && <p role="alert">De spots konden niet geladen worden.</p>}
        {!lijst.isPending && !lijst.isError && totaal === 0 && <p>{afzender ? `Geen spots van ${afzender} gevonden.` : q || vraag.categorie ? 'Niets gevonden.' : 'Nog geen spots — eerste keer ophalen duurt enkele minuten'}</p>}
        <ul className={styles.raster}>{spots.map(spot => <Kaart key={spot.messageId} spot={spot} info={infoPerSpot.get(spot.messageId) ?? null} />)}</ul>
        {lijst.hasNextPage && <button className={styles.meer} onClick={() => void lijst.fetchNextPage()} disabled={lijst.isFetchingNextPage}>{lijst.isFetchingNextPage ? 'Laden…' : 'Meer laden'}</button>}
      </section>
    </div>
  </>
}
