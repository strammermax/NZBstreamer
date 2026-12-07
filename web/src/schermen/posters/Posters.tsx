import { useCallback, useEffect, useRef, useState } from 'react'
import { keepPreviousData, useInfiniteQuery, useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiFout } from '../../api/client'
import type { Categorie, FilmInfo, Spot, SpotVraag } from '../../api/typen'
import { metadataBeschikbaar, metadataNietBeschikbaar } from '../../api/metadataSessie'
import { grootte } from '../../onderdelen/opmaak'
import { ga } from '../../onderdelen/route'
import { onthoudLijst } from '../../onderdelen/lijst'
import { BewaardeSter } from '../../onderdelen/BewaardeSter'
import styles from './Posters.module.css'
import { CATEGORIEEN, type ZoekvraagUi } from './categorieen'
import { filteringActief, leesWeergave, zichtbareCategorie, toonSpot, schrijfWeergave, WEERGAVE_EVENT, type SpotWeergaveInstellingen } from './weergaveInstellingen'

const sorteervelden = ['datum', 'titel', 'grootte', 'afzender', 'score'] as const
const leesSorteerRoute = (): Pick<ZoekvraagUi, 'sorteer' | 'oplopend'> => {
  try {
    const params = new URLSearchParams(window.location.hash.split('?')[1] ?? '')
    const sorteer = params.get('sorteer')
    if (sorteer && sorteervelden.includes(sorteer as typeof sorteervelden[number])) return { sorteer: sorteer as ZoekvraagUi['sorteer'], oplopend: params.get('oplopend') === 'true' }
    const [bewaard, richting] = (localStorage.getItem('nzbstreamer.spots.sortering') ?? '').split(':')
    if (sorteervelden.includes(bewaard as typeof sorteervelden[number])) return { sorteer: bewaard as ZoekvraagUi['sorteer'], oplopend: richting === 'asc' }
  } catch {}
  return { sorteer: 'datum', oplopend: false }
}
const leesZoekvraagRoute = (): ZoekvraagUi => {
  const params = new URLSearchParams(window.location.hash.split('?')[1] ?? '')
  const veld = params.get('veld')
  const routeSorteer = leesSorteerRoute()
  const categorie = params.get('categorie') as ZoekvraagUi['categorie']
  return {
    ...(params.has('q') ? { tekst: params.get('q')! } : params.has('jaar') ? { tekst: params.get('jaar')! } : {}),
    ...(veld === 'titel' || veld === 'spotter' || veld === 'jaar' ? { veld } : params.has('jaar') ? { veld: 'jaar' } : { veld: 'alles' }),
    ...(categorie && CATEGORIEEN.some(item => item.id === categorie) ? { categorie } : {}),
    ...(params.has('subfilters') ? { subfilters: params.get('subfilters')!.split(',').filter(Boolean) } : {}),
    ...(params.get('bewaard') === 'true' ? { bewaard: true } : {}),
    ...routeSorteer,
  }
}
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

type SubFilter = { id: string; label: string; code?: string; group?: string; match?: (spot: Spot, all: Spot[]) => boolean }
const codeFilters = (groep: string, codes: [string, string][]): SubFilter[] => codes.map(([code, label]) => ({ id: code, code, group: groep, label: `${groep} · ${label}` }))
const videoFilters = [
  ...codeFilters('Formaat', [['a0', 'DivX'], ['a1', 'WMV'], ['a2', 'MPG'], ['a3', 'DVD5'], ['a4', 'HD other'], ['a6', 'Blu-ray'], ['a7', 'HD-DVD'], ['a8', 'WMVHD'], ['a9', 'x264'], ['a10', 'DVD9'], ['a14', '3D'], ['a15', 'UHD']]),
  ...codeFilters('Bron', [['b0', 'CAM'], ['b3', 'Retail'], ['b4', 'TV'], ['b7', 'R5'], ['b9', 'Telesync'], ['b11', 'WEB-DL'], ['b12', 'WEBRip'], ['b13', 'HDRip']]),
  ...codeFilters('Taal/ondertitels', [['c0', 'Geen ondertitels'], ['c1', 'NL extern'], ['c2', 'NL ingebakken'], ['c3', 'EN extern'], ['c4', 'EN ingebakken'], ['c6', 'NL beschikbaar'], ['c7', 'EN beschikbaar'], ['c10', 'Engels gesproken'], ['c11', 'Nederlands gesproken'], ['c12', 'Duits gesproken'], ['c13', 'Frans gesproken'], ['c14', 'Spaans gesproken'], ['c15', 'Aziatisch gesproken']]),
  ...codeFilters('Genre', [['d0', 'Actie'], ['d1', 'Avontuur'], ['d2', 'Animatie'], ['d3', 'Cabaret'], ['d4', 'Komedie'], ['d5', 'Misdaad'], ['d6', 'Documentaire'], ['d7', 'Drama'], ['d8', 'Familie'], ['d9', 'Fantasie'], ['d10', 'Filmhuis'], ['d11', 'Televisie'], ['d12', 'Horror'], ['d13', 'Muziek'], ['d14', 'Musical'], ['d15', 'Mysterie'], ['d16', 'Romantiek'], ['d17', 'Sciencefiction'], ['d18', 'Sport'], ['d19', 'Korte film'], ['d20', 'Thriller'], ['d21', 'Oorlog'], ['d22', 'Western'], ['d28', 'Aziatisch'], ['d29', 'Anime'], ['d41', 'Historie'], ['d50', 'Detective'], ['d51', 'Dieren'], ['d52', 'Humor'], ['d54', 'Waargebeurd']]),
]
const bookFilters = [
  ...codeFilters('Formaat', [['a5', 'ePub'], ['a11', 'PDF']]), ...codeFilters('Bron', [['b3', 'Retail'], ['b10', 'Scan']]),
  ...codeFilters('Taal', [['c10', 'Engels'], ['c11', 'Nederlands'], ['c12', 'Duits'], ['c13', 'Frans'], ['c14', 'Spaans'], ['c15', 'Aziatisch']]),
  ...codeFilters('Genre', [['d1', 'Avontuur'], ['d5', 'Misdaad'], ['d7', 'Drama'], ['d9', 'Fantasie'], ['d15', 'Mysterie'], ['d16', 'Romantiek'], ['d17', 'Sciencefiction'], ['d20', 'Thriller'], ['d21', 'Oorlog'], ['d30', 'Cover'], ['d31', 'Stripboek'], ['d32', 'Cartoons'], ['d33', 'Jeugd'], ['d34', 'Zakelijk'], ['d35', 'Computer'], ['d36', 'Hobby'], ['d37', 'Koken'], ['d38', 'Handwerken'], ['d39', 'Knutsels'], ['d40', 'Gezondheid'], ['d41', 'Historie'], ['d42', 'Psychologie'], ['d43', 'Krant'], ['d44', 'Tijdschrift'], ['d45', 'Wetenschap'], ['d46', 'Vrouw'], ['d47', 'Religie'], ['d48', 'Roman'], ['d49', 'Biografie'], ['d50', 'Detective'], ['d51', 'Dieren'], ['d52', 'Humor'], ['d53', 'Reizen'], ['d55', 'Non-fictie'], ['d57', 'Poëzie'], ['d58', 'Sprookje'], ['d59', 'Techniek'], ['d60', 'Kunst']]),
]
const musicFilters = [
  ...codeFilters('Type', [['z0', 'Album'], ['z1', 'Liveset'], ['z2', 'Podcast'], ['z3', 'Luisterboek']]),
  ...codeFilters('Formaat', [['a0', 'MP3'], ['a1', 'WMA'], ['a2', 'WAV'], ['a3', 'OGG'], ['a4', 'EAC'], ['a5', 'DTS'], ['a6', 'AAC'], ['a7', 'APE'], ['a8', 'FLAC']]),
  ...codeFilters('Bron', [['b0', 'CD'], ['b1', 'Radio'], ['b3', 'DVD'], ['b5', 'Vinyl'], ['b6', 'Stream']]),
  ...codeFilters('Bitrate', [['c0', 'Variabel'], ['c1', '< 96 kbit'], ['c2', '96 kbit'], ['c3', '128 kbit'], ['c4', '160 kbit'], ['c5', '192 kbit'], ['c6', '256 kbit'], ['c7', '320 kbit'], ['c8', 'Lossless'], ['c9', 'Overig']]),
  ...codeFilters('Genre', [['d0', 'Blues'], ['d1', 'Verzamelalbum'], ['d2', 'Cabaret'], ['d3', 'Dance'], ['d4', 'Diverse'], ['d5', 'Hardcore'], ['d7', 'Jazz'], ['d8', 'Jeugd'], ['d9', 'Klassiek'], ['d11', 'Nederlands'], ['d13', 'Pop'], ['d14', 'R&B'], ['d15', 'Hiphop'], ['d16', 'Reggae'], ['d18', 'Rock'], ['d19', 'Soundtrack'], ['d23', 'Disco'], ['d24', 'Klassiekers'], ['d25', 'Metal'], ['d26', 'Country'], ['d27', 'Dubstep'], ['d28', 'Nederhop'], ['d29', 'Drum & bass'], ['d30', 'Electro'], ['d31', 'Folk'], ['d32', 'Soul'], ['d33', 'Trance'], ['d34', 'Balkan'], ['d35', 'Techno'], ['d36', 'Ambient'], ['d37', 'Latin'], ['d38', 'Live']]),
]
const gameFilters: SubFilter[] = [
  ...codeFilters('Platform', [['a0', 'Windows'], ['a1', 'Mac'], ['a2', 'Linux'], ['a3', 'PlayStation'], ['a4', 'PlayStation 2'], ['a5', 'PSP'], ['a6', 'Xbox'], ['a7', 'Xbox 360'], ['a8', 'Gameboy Advance'], ['a9', 'GameCube'], ['a10', 'Nintendo DS'], ['a11', 'Wii'], ['a12', 'PS3'], ['a13', 'Windows Phone'], ['a14', 'iOS'], ['a15', 'Android'], ['a16', '3DS'], ['a17', 'PS4'], ['a18', 'Xbox One']]),
  ...codeFilters('Uitgave', [['b1', 'Rip'], ['b2', 'Retail'], ['b3', 'DLC'], ['b5', 'Patch'], ['b6', 'Crack']]),
  ...codeFilters('Genre', [['c0', 'Actie'], ['c1', 'Avontuur'], ['c2', 'Strategie'], ['c3', 'Rollenspel'], ['c4', 'Simulatie'], ['c5', 'Race'], ['c6', 'Vliegen'], ['c7', 'Shooter'], ['c8', 'Platform'], ['c9', 'Sport'], ['c10', 'Jeugd'], ['c11', 'Puzzel'], ['c13', 'Bordspel'], ['c14', 'Kaarten'], ['c15', 'Educatie'], ['c16', 'Muziek'], ['c17', 'Familie']]),
  { id: 'game_update', label: 'Update / DLC', match: s => /update|patch|hotfix|\bdlc\b|addon/i.test(s.titel) },
  { id: 'game_vr', label: 'VR', match: s => /\bvr\b|virtual reality|oculus|steamvr|psvr/i.test(s.titel) },
  { id: 'game_nl', label: 'Nederlands', match: s => /\b(nl|nld|nederlands|dutch|nlsubs?)\b/i.test(s.titel) },
]
const appFilters = [
  ...codeFilters('Platform', [['a0', 'Windows'], ['a1', 'Mac'], ['a2', 'Linux'], ['a3', 'OS/2'], ['a4', 'Windows Phone'], ['a5', 'Navigatie'], ['a6', 'iOS'], ['a7', 'Android']]),
  ...codeFilters('Type', [['b0', 'Audio'], ['b1', 'Video'], ['b2', 'Graphics'], ['b6', 'Plugins'], ['b15', 'Download'], ['b23', 'Beveiliging'], ['b24', 'Systeem'], ['b25', 'Overig'], ['b26', 'Educatie'], ['b27', 'Office'], ['b28', 'Internet']]),
]
const eroticFilters = codeFilters('Genre', [['d72', 'Bi'], ['d73', 'Lesbisch'], ['d74', 'Homo'], ['d75', 'Hetero'], ['d76', 'Amateur'], ['d77', 'Groep'], ['d78', 'POV'], ['d79', 'Solo'], ['d80', 'Jong (18+)'], ['d81', 'Soft'], ['d82', 'Fetisj'], ['d83', 'Mature'], ['d84', 'BBW'], ['d85', 'SM'], ['d86', 'Hard'], ['d87', 'Dark'], ['d88', 'Hentai'], ['d89', 'Buiten']])
const latestFilters: SubFilter[] = [
  { id: 'laatste_update', label: 'Laatste update', match: (s, all) => Date.parse(s.datum) >= Math.max(...all.map(x => Date.parse(x.datum))) - 4 * 3_600_000 },
  { id: 'vandaag', label: 'Vandaag', match: (s, all) => new Date(s.datum).toDateString() === new Date(Math.max(...all.map(x => Date.parse(x.datum)))).toDateString() },
  { id: '24u', label: 'Laatste 24 uur', match: (s, all) => Date.parse(s.datum) >= Math.max(...all.map(x => Date.parse(x.datum))) - 86_400_000 },
  { id: '7d', label: 'Laatste 7 dagen', match: (s, all) => Date.parse(s.datum) >= Math.max(...all.map(x => Date.parse(x.datum))) - 7 * 86_400_000 },
  { id: 'reacties', label: 'Met reacties', match: s => (s.reacties ?? 0) > 0 },
  { id: 'populair', label: 'Populair (5+)', match: s => (s.reacties ?? 0) >= 5 },
  { id: 'groot', label: 'Groter dan 10 GB', match: s => s.grootte >= 10 * 1024 ** 3 },
]
const resolutieFilters: SubFilter[] = [
  { id: '2160p', label: '2160p / 4K', match: s => /2160p|\b4k\b/i.test(`${s.titel} ${s.tag}`) || s.subCats.includes('a15') },
  { id: '1080p', label: '1080p', match: s => /1080p|1080i/i.test(`${s.titel} ${s.tag}`) },
  { id: '720p', label: '720p', match: s => /720p/i.test(`${s.titel} ${s.tag}`) },
  { id: 'x265', label: 'x265 / HEVC', match: s => /x265|h265|hevc/i.test(`${s.titel} ${s.tag}`) },
]
const SUBFILTERS_OPEN_KEY = 'nzbstreamer.spots.subfilters.open'
const filterLabel = (filter: SubFilter) => filter.group ? filter.label.slice(filter.group.length + 3) : filter.label
const filterGroep = (filter: SubFilter) => {
  if (filter.group === 'Formaat') return 'Formaat'
  if (filter.group === 'Bron') return 'Bron'
  if (filter.group?.startsWith('Taal')) return 'Taal/ondertitels'
  if (filter.group === 'Genre') return 'Genre'
  if (['2160p', '1080p', '720p', 'x265'].includes(filter.id)) return 'Resolutie'
  return 'Overig'
}
const SUBFILTERS: Record<Categorie | 'alles', SubFilter[]> = {
  alles: latestFilters,
  beeld: [...videoFilters, ...resolutieFilters], series: [...videoFilters, ...resolutieFilters, { id: 'seizoen', label: 'Compleet seizoen', match: s => /compleet|complete|season|seizoen/i.test(s.titel) }],
  boeken: bookFilters, muziek: musicFilters, spellen: gameFilters, applicaties: appFilters,
  erotiek: [...videoFilters.filter(filter => !filter.code?.startsWith('d')), ...eroticFilters, ...resolutieFilters],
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
    <BewaardeSter messageId={spot.messageId} className={styles.bewaarSter} />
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
    <BewaardeSter messageId={spot.messageId} />
    <button className={styles.titel} onClick={() => void openSpot(spot)}>{spot.titel}</button>
    {instellingen.kaartvelden.imdb && (info?.waardering ?? spot.waardering) != null && <span>IMDb ★ {(info?.waardering ?? spot.waardering)!.toLocaleString('nl-NL', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}</span>}
    {instellingen.kaartvelden.reacties && spot.reacties !== undefined && <span>💬 {spot.reacties}</span>}
    {instellingen.kaartvelden.grootte && <span>{grootte(spot.grootte)}</span>}
    {instellingen.kaartvelden.afzender && <span>{spot.poster || 'Onbekende afzender'}</span>}
    {instellingen.kaartvelden.datum && <time dateTime={spot.datum}>{relatief(spot.datum)}</time>}
  </li>
}

export function Posters({ poster: routePoster }: { poster?: string }) {
  const [vraag, zetVraag] = useState<ZoekvraagUi>(leesZoekvraagRoute)
  const [zoek, zetZoek] = useState(vraag.tekst ?? '')
  const [q, zetQ] = useState(zoek)
  const [filtersOpen, zetFiltersOpen] = useState(() => {
    try { return localStorage.getItem(SUBFILTERS_OPEN_KEY) === 'true' } catch { return false }
  })
  const zoekveld = useRef<HTMLInputElement>(null)
  // De categorie kies je in het menu links; dat wijzigt alleen het adres.
  useEffect(() => {
    const uitAdres = () => {
      if (!/^(#\/?)?(\?.*)?$/.test(window.location.hash)) return
      const nieuw = leesZoekvraagRoute()
      zetVraag(oud => oud.categorie === nieuw.categorie ? oud : { ...oud, categorie: nieuw.categorie, subfilters: nieuw.subfilters ?? [] })
    }
    window.addEventListener('hashchange', uitAdres)
    return () => window.removeEventListener('hashchange', uitAdres)
  }, [])
  const zoekTimer = useRef<number | null>(null)
  const [weergave, zetWeergave] = useState<SpotWeergaveInstellingen>(leesWeergave)
  const [afzenderState, zetAfzenderState] = useState(() => ({ route: routePoster, value: routePoster ?? '' }))
  const afzender = afzenderState.route === routePoster ? afzenderState.value : routePoster ?? ''
  const zetAfzender = (value: string) => zetAfzenderState({ route: routePoster, value })
  const queryClient = useQueryClient()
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
  const wijzig = useCallback((v: ZoekvraagUi) => {
    zetVraag(v)
    const params = new URLSearchParams()
    if (routePoster) params.set('poster', routePoster)
    if (v.tekst) params.set('q', v.tekst)
    if (v.veld && v.veld !== 'alles') params.set('veld', v.veld)
    if (v.veld === 'jaar' && v.tekst) { params.delete('q'); params.set('jaar', v.tekst) }
    if (v.categorie) params.set('categorie', v.categorie)
    if (v.subfilters?.length) params.set('subfilters', v.subfilters.join(','))
    if (v.bewaard) params.set('bewaard', 'true')
    if (v.sorteer) params.set('sorteer', v.sorteer)
    if (v.oplopend) params.set('oplopend', 'true')
    const volgendeHash = `/${params.size ? `?${params}` : ''}`
    if (window.location.hash.replace(/^#/, '') !== volgendeHash) window.location.hash = volgendeHash
  }, [routePoster])
  useEffect(() => {
    return () => { if (zoekTimer.current !== null) window.clearTimeout(zoekTimer.current) }
  }, [])
  const categorieen = CATEGORIEEN.filter(c => zichtbareCategorie(c.id, weergave))
  const gekozenCategorie = categorieen.some(c => c.id === vraag.categorie) ? vraag.categorie : undefined
  const gekozenHoofdcategorie = gekozenCategorie && gekozenCategorie !== 'nieuw' && gekozenCategorie !== 'laatste24' ? gekozenCategorie : undefined
  const subfilters = [...(gekozenHoofdcategorie ? SUBFILTERS[gekozenHoofdcategorie] : []), ...SUBFILTERS.alles]
  const geselecteerdeSubfilters = vraag.subfilters ?? []
  const subfilterGroepen = ['Formaat', 'Bron', 'Taal/ondertitels', 'Genre', 'Resolutie', 'Overig'].map(groep => ({
    groep,
    filters: subfilters.filter(filter => filterGroep(filter) === groep),
  })).filter(item => item.filters.length > 0)
  const zetFiltersOpenOpgeslagen = (open: boolean) => {
    zetFiltersOpen(open)
    try { localStorage.setItem(SUBFILTERS_OPEN_KEY, String(open)) } catch {}
  }
  const categorie = gekozenCategorie && gekozenCategorie !== 'nieuw' && gekozenCategorie !== 'laatste24' ? mapping[gekozenCategorie] : undefined
  const subCodesPerGroep = new Map<string, string[]>()
  for (const filter of subfilters.filter(filter => filter.code && geselecteerdeSubfilters.includes(filter.id))) {
    const codes = subCodesPerGroep.get(filter.group!) ?? []
    codes.push(filter.code!)
    subCodesPerGroep.set(filter.group!, codes)
  }
  const subCodes = [...subCodesPerGroep.values()].map(codes => codes.join('|'))
  const alleSubCodes = [...(categorie?.sub ? [categorie.sub] : []), ...subCodes]
  const zoekmodus = vraag.veld ?? 'alles'
  const basis: Omit<SpotVraag, 'pagina'> = {
    ...(q && zoekmodus !== 'jaar' ? { q } : {}),
    ...(zoekmodus === 'titel' || zoekmodus === 'spotter' ? { veld: zoekmodus } : {}),
    ...(q && zoekmodus === 'jaar' ? { jaar: q } : {}),
    ...(categorie ? { categorie: categorie.categorie } : {}),
    ...(alleSubCodes.length ? { sub: alleSubCodes.join(',') } : {}),
    ...(afzender ? { poster: afzender } : {}),
    ...(vraag.bewaard ? { bewaard: true } : {}),
    ...(weergave.gegroepeerd ? { gegroepeerd: true } : {}),
    ...(vraag.sorteer ? { sorteer: vraag.sorteer, oplopend: vraag.oplopend ?? false } : {}),
  }
  const lijst = useInfiniteQuery({ queryKey: ['spots', basis, weergave.perPagina], initialPageParam: 1, queryFn: ({ pageParam }) => api.spots({ ...basis, pagina: pageParam, perPagina: weergave.perPagina }), getNextPageParam: (last, pages) => pages.flatMap(p => p.spots).length < last.totaal ? pages.length + 1 : undefined, placeholderData: keepPreviousData })
  const sync = useQuery({ queryKey: ['spots-sync'], queryFn: api.spotsSyncStatus, refetchInterval: 5000 })
  const startSync = useMutation({ mutationFn: api.spotsSyncStart, onSuccess: status => { queryClient.setQueryData(['spots-sync'], status); void queryClient.invalidateQueries({ queryKey: ['spots-sync'] }) } })
  const syncWasBezig = useRef(false)
  useEffect(() => {
    if (syncWasBezig.current && sync.data && !sync.data.bezig) void queryClient.invalidateQueries({ queryKey: ['spots'] })
    syncWasBezig.current = sync.data?.bezig ?? false
  }, [sync.data?.bezig, queryClient])
  const opgehaald = lijst.data?.pages.flatMap(p => p.spots) ?? []
  const spots = opgehaald.filter(spot => toonSpot(spot, weergave) && subfilters.filter(filter => geselecteerdeSubfilters.includes(filter.id)).every(filter => !filter.match || filter.match(spot, opgehaald)))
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
  const ongeveer = filteringActief(weergave) || subfilters.some(filter => filter.match && geselecteerdeSubfilters.includes(filter.id))
  const laatst = sync.data?.laatsteRonde ? relatief(sync.data.laatsteRonde) : null
  const wisAfzender = () => { zetAfzender(''); window.location.hash = '/' }

  return <>
    <div className={styles.sync}>
      <div className={styles.syncInfo} role="status" aria-live="polite">
        {sync.data?.bezig ? <><span>Bezig met ophalen… {sync.data.nieuwLaatsteRonde.toLocaleString('nl-NL')} nieuwe spots gevonden</span><small>Artikel {sync.data.laatste.toLocaleString('nl-NL')} van {sync.data.hoogste.toLocaleString('nl-NL')}</small><progress aria-label="Spotsynchronisatie loopt" /></>
          : sync.data?.fout ? <span role="alert">Fout bij ophalen: {sync.data.fout}</span>
            : startSync.isError ? <span role="alert">Synchronisatie starten is mislukt: {startSync.error.message}</span>
              : laatst ? <><span>{sync.data?.nieuwLaatsteRonde ? `${sync.data.nieuwLaatsteRonde.toLocaleString('nl-NL')} nieuwe spots opgehaald · ` : ''}Laatst bijgewerkt {laatst}</span><small>{sync.data?.spots.toLocaleString('nl-NL') ?? 0} spots geïndexeerd</small></>
                : sync.isError ? <span role="alert">Synchronisatiestatus kon niet worden geladen.</span> : <span>Spotsynchronisatie nog niet uitgevoerd</span>}
      </div>
      <button onClick={() => startSync.mutate()} disabled={sync.data?.bezig || startSync.isPending}>{startSync.isPending ? 'Starten…' : sync.data?.bezig ? 'Bezig…' : '↻ Nu ophalen'}</button>
    </div>
    {afzender && <div className={styles.afzenderFilter}><span>Afzender: {afzender}</span><button type="button" aria-label="Afzenderfilter wissen" onClick={wisAfzender}>✕</button></div>}
    <div className={styles.indeling}>
      <section className={styles.rechts}>
        <div className={styles.zoekbalk}>
          <label className={styles.keuze}>Zoeken in
            <select aria-label="Zoeken in" value={vraag.veld ?? 'alles'} onChange={e => { const tekst = zoek.trim(); zetQ(tekst); wijzig({ ...vraag, veld: e.target.value as NonNullable<ZoekvraagUi['veld']>, tekst }) }}>
              <option value="alles">Alles</option><option value="titel">Titel</option><option value="spotter">Spotter</option><option value="jaar">Jaar</option>
            </select>
          </label>
          <input ref={zoekveld} className={styles.zoek} type="search" inputMode={vraag.veld === 'jaar' ? 'text' : undefined} placeholder={vraag.veld === 'jaar' ? '2010 of 2005-2010…' : 'Zoeken…'} aria-label={vraag.veld === 'jaar' ? 'Jaar of jaarbereik' : 'Zoekterm'} value={zoek} onChange={e => {
            const waarde = e.target.value
            zetZoek(waarde)
            if (zoekTimer.current !== null) window.clearTimeout(zoekTimer.current)
            zoekTimer.current = window.setTimeout(() => {
              const tekst = waarde.trim()
              zetQ(tekst)
              if (tekst !== vraag.tekst) wijzig({ ...vraag, tekst })
            }, 300)
          }} />
          <label className={styles.keuze}>Sorteren
            <select aria-label="Sorteren" value={`${vraag.sorteer ?? 'datum'}-${vraag.oplopend ? 'asc' : 'desc'}`} onChange={e => {
              const [sorteer, richting] = e.target.value.split('-') as [NonNullable<ZoekvraagUi['sorteer']>, 'asc' | 'desc']
              const tekst = zoek.trim()
              zetQ(tekst)
              try { localStorage.setItem('nzbstreamer.spots.sortering', `${sorteer}:${richting}`) } catch {}
              wijzig({ ...vraag, tekst, sorteer, oplopend: richting === 'asc' })
            }}>
              <option value="datum-desc">Datum · nieuwste</option><option value="datum-asc">Datum · oudste</option>
              <option value="titel-asc">Titel · A–Z</option><option value="titel-desc">Titel · Z–A</option>
              <option value="grootte-desc">Omvang · grootste</option><option value="grootte-asc">Omvang · kleinste</option>
              <option value="afzender-asc">Afzender · A–Z</option><option value="afzender-desc">Afzender · Z–A</option>
              <option value="score-desc">Cijfer · hoog</option><option value="score-asc">Cijfer · laag</option>
            </select>
          </label>
          <label className={styles.samenvoegen}><input type="checkbox" checked={weergave.gegroepeerd} onChange={e => schrijfWeergave({ ...weergave, gegroepeerd: e.target.checked })} /> Versies samenvoegen</label>
          <button type="button" aria-pressed={vraag.bewaard ?? false} className={vraag.bewaard ? styles.filterActief : undefined} onClick={() => { const tekst = zoek.trim(); zetQ(tekst); wijzig({ ...vraag, tekst, bewaard: !vraag.bewaard }) }}>★ Bewaard</button>
        </div>
        <section className={styles.subFilters} aria-label="Subfilters">
          <button type="button" aria-expanded={filtersOpen} aria-controls="spots-subfilters-paneel" onClick={() => zetFiltersOpenOpgeslagen(!filtersOpen)}>
            Filters{geselecteerdeSubfilters.length > 0 ? ` (${geselecteerdeSubfilters.length})` : ''}
          </button>
          {!filtersOpen && geselecteerdeSubfilters.length > 0 && <div className={styles.actieveSubfilters} aria-label="Actieve filters">
            {subfilters.filter(filter => geselecteerdeSubfilters.includes(filter.id)).map(filter => <button key={filter.id} type="button" aria-label={`Filter ${filterLabel(filter)} verwijderen`}
              onClick={() => wijzig({ ...vraag, subfilters: geselecteerdeSubfilters.filter(id => id !== filter.id) })}>{filterLabel(filter)} ×</button>)}
            <button type="button" onClick={() => wijzig({ ...vraag, subfilters: [] })}>Alles wissen</button>
          </div>}
          <div id="spots-subfilters-paneel" className={styles.subFilterPaneel} hidden={!filtersOpen} aria-label="Subfilteropties; Ctrl of Command selecteert meerdere">
            {subfilterGroepen.map(({ groep, filters }) => <fieldset key={groep} className={styles.subFilterGroep}>
              <legend>{groep}</legend>
              {filters.map(filter => <button key={filter.id} type="button" aria-pressed={geselecteerdeSubfilters.includes(filter.id)} className={geselecteerdeSubfilters.includes(filter.id) ? styles.filterActief : undefined}
                onClick={event => {
                  const actief = geselecteerdeSubfilters.includes(filter.id)
                  const volgende = event.ctrlKey || event.metaKey
                    ? actief ? geselecteerdeSubfilters.filter(id => id !== filter.id) : [...geselecteerdeSubfilters, filter.id]
                    : actief && geselecteerdeSubfilters.length === 1 ? [] : [filter.id]
                  wijzig({ ...vraag, subfilters: volgende })
                }}>{filterLabel(filter)}</button>)}
            </fieldset>)}
          </div>
        </section>
        {totaal > 0 && <p className={styles.totaal}>{ongeveer ? 'ongeveer ' : ''}{totaal.toLocaleString('nl-NL')} spots</p>}
        {lijst.isPending && <p>Laden…</p>}
        {lijst.isError && <p role="alert">De spots konden niet geladen worden.</p>}
        {!lijst.isPending && !lijst.isError && totaal === 0 && <p>{vraag.bewaard ? 'Nog niets bewaard. Klik op ☆ bij een spot.' : afzender ? `Geen spots van ${afzender} gevonden.` : q || gekozenCategorie ? 'Niets gevonden.' : 'Nog geen spots — eerste keer ophalen duurt enkele minuten'}</p>}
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
