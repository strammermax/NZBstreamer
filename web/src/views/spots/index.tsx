import { useEffect, useRef, useState, type CSSProperties } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Badge, Button, Card, Spinner } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'
import { leesWeergave, schrijfWeergave, toonSpot } from '@/views/spots/filterState/weergaveInstellingen'
import type { Categorie } from '@/api/typen'
import FilterBalk from './FilterBalk'
import { SUBFILTERS } from './filters'
import SpotKaart from './SpotKaart'
import SpotTabel from './SpotTabel'
import Treffers from '../wensen/Treffers'
import { useSabIngebouwd } from '@/onderdelen/pluginActies'
import type { FilmInfo, Spot } from './types'
import { leesFavorieteSpotters, schrijfFavorieteSpotters, wisselFavorieteSpotter } from './favorieteSpotters'
import { paginaMetPaginatoets } from './paginatoets'

const CATEGORIEEN: Record<string, { naam: string; categorie: number; sub?: string }> = {
  beeld: { naam: 'Films', categorie: 0, sub: 'z0' },
  series: { naam: 'Series', categorie: 0, sub: 'z1' },
  boeken: { naam: 'Boeken', categorie: 0, sub: 'z2' },
  erotiek: { naam: 'Erotiek', categorie: 0, sub: 'z3' },
  muziek: { naam: 'Muziek', categorie: 1 },
  spellen: { naam: 'Spellen', categorie: 2 },
  applicaties: { naam: 'Apps', categorie: 3 },
}

async function json<T>(url: string, init?: RequestInit): Promise<T> {
  const antwoord = await fetch(url, init)
  if (!antwoord.ok) throw new Error(`De server antwoordde met ${antwoord.status}`)
  return antwoord.json() as Promise<T>
}

const SpotsPagina = () => {
  const [adres] = useSearchParams()
  const gekozen = CATEGORIEEN[adres.get('categorie') ?? '']
  const q = adres.get('q') ?? ''
  const [favorieteSpotters, setFavorieteSpotters] = useState(leesFavorieteSpotters)
  // Instellingen → Weergave; bij het openen van het scherm gelezen.
  const [weergave, setWeergave] = useState(leesWeergave)
  const sleutel = `${adres}|${weergave.gegroepeerd}|${favorieteSpotters.join(',')}`
  const categorieId = adres.get('categorie') as Categorie | null
  const subfilters = [...(categorieId && gekozen ? SUBFILTERS[categorieId] : []), ...SUBFILTERS.alles]
  const gekozenFilters = (adres.get('subfilters') ?? '').split(',')
  const actief = subfilters.filter((f) => gekozenFilters.includes(f.id))
  // Filters met een code gaan naar de server; de andere kijken naar de al geladen spots.
  const opPagina = actief.filter((f) => f.match)
  const autoLaden = weergave.autoLaden && opPagina.length === 0

  const [spots, setSpots] = useState<Spot[]>([])
  const [info, setInfo] = useState<Record<string, FilmInfo | null>>({})
  const [totaal, setTotaal] = useState(0)
  const [serieAantallen, setSerieAantallen] = useState<{ uniek: number; totaal: number } | null>(null)
  const [pagina, setPagina] = useState(1)
  const [bezig, setBezig] = useState(true)
  const [fout, setFout] = useState('')
  const [bewaard, setBewaard] = useState<Set<string>>(new Set())
  const sab = useSabIngebouwd()
  const vorigeSleutel = useRef(sleutel)
  const onderkant = useRef<HTMLDivElement>(null)
  const meer = !bezig && !fout && spots.length > 0 && pagina * weergave.perPagina < totaal

  useEffect(() => {
    const blader = (event: KeyboardEvent) => {
      const doel = event.target
      if (event.defaultPrevented || (doel instanceof HTMLElement && (doel.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(doel.tagName)))) return
      const nieuw = paginaMetPaginatoets(event.key, pagina, meer)
      if (nieuw === pagina) return
      event.preventDefault()
      setPagina(nieuw)
    }
    window.addEventListener('keydown', blader)
    return () => window.removeEventListener('keydown', blader)
  }, [pagina, meer])

  // Komt de onderkant in de buurt, dan de volgende pagina ophalen.
  useEffect(() => {
    const doel = onderkant.current
    if (!autoLaden || !meer || !doel || !('IntersectionObserver' in window)) return
    const kijker = new IntersectionObserver(
      (items) => {
        if (!items.some((i) => i.isIntersecting)) return
        kijker.disconnect()
        setPagina((p) => p + 1)
      },
      { rootMargin: '800px' },
    )
    kijker.observe(doel)
    return () => kijker.disconnect()
  }, [meer, pagina, autoLaden])

  useEffect(() => {
    void json<string[]>('/api/spots/bewaard').then((ids) => setBewaard(new Set(ids))).catch(() => {})
  }, [])

  useEffect(() => {
    if (adres.get('categorie') !== 'series') return
    const afbreken = new AbortController()
    void json<{ uniek: number; totaal: number }>('/api/spots/series-aantallen', { signal: afbreken.signal }).then(setSerieAantallen).catch(() => {})
    return () => afbreken.abort()
  }, [adres.get('categorie')])

  useEffect(() => {
    // Andere categorie of zoekterm: opnieuw bij pagina 1 beginnen.
    if (vorigeSleutel.current !== sleutel) {
      vorigeSleutel.current = sleutel
      if (pagina !== 1) {
        setPagina(1)
        return
      }
    }
    const afbreken = new AbortController()
    const vraag = new URLSearchParams({ pagina: String(pagina), perPagina: String(weergave.perPagina), gegroepeerd: String(weergave.gegroepeerd) })
    if (gekozen) vraag.set('categorie', String(gekozen.categorie))
    const codes = new Map<string, string[]>()
    for (const f of actief) if (f.code) codes.set(f.group!, [...(codes.get(f.group!) ?? []), f.code])
    const sub = [...(gekozen?.sub ? [gekozen.sub] : []), ...(!gekozen && adres.get('alleenSeries') === 'true' ? ['z1'] : []), ...[...codes.values()].map((c) => c.join('|'))]
    if (sub.length) vraag.set('sub', sub.join(','))
    if (q) vraag.set('q', q)
    for (const naam of ['veld', 'jaar', 'bewaard', 'poster', 'minimumCijfer', 'beginletter']) {
      const waarde = adres.get(naam)
      if (waarde) vraag.set(naam, waarde)
    }
    if (adres.get('favorieteSpotters') === 'true') vraag.set('spotterIds', favorieteSpotters.join(',') || '!')
    const [sorteer, richting] = (adres.get('sorteer') ?? 'datum-desc').split('-')
    vraag.set('sorteer', sorteer)
    vraag.set('oplopend', String(richting === 'asc'))
    setBezig(true)
    setFout('')
    if (pagina === 1) setSpots([])
    json<{ totaal: number; spots: Spot[] }>(`/api/spots?${vraag}`, { signal: afbreken.signal })
      .then((lijst) => {
        setTotaal(lijst.totaal)
        setSpots((oud) => (pagina === 1 ? lijst.spots : [...oud, ...lijst.spots]))
        setBezig(false)
        if (!lijst.spots.length) return
        // Cijfers komen apart (TMDB); zonder sleutel blijven de kaarten gewoon zonder cijfer.
        void json<{ messageId: string; info: FilmInfo | null }[]>('/api/spots/info', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ ids: lijst.spots.map((s) => s.messageId) }),
        })
          .then((rijen) => setInfo((oud) => ({ ...oud, ...Object.fromEntries(rijen.map((r) => [r.messageId, r.info])) })))
          .catch(() => {})
      })
      .catch((e: Error) => {
        if (e.name === 'AbortError') return
        setFout('De spots konden niet worden geladen. Draait de server?')
        setBezig(false)
      })
    return () => afbreken.abort()
  }, [sleutel, pagina])

  const zichtbaar = spots.filter((s) => toonSpot(s, weergave) && opPagina.every((f) => f.match!(s, spots)))

  // Voor Vorige en Volgende op de detailpagina.
  const ids = zichtbaar.map((s) => s.messageId).join('\n')
  useEffect(() => {
    if (ids) sessionStorage.setItem('spotlijst', JSON.stringify(ids.split('\n')))
  }, [ids])

  const wisselBewaard = async (id: string) => {
    const aan = !bewaard.has(id)
    const antwoord = await fetch(`/api/spots/${encodeURIComponent(id)}/bewaard`, { method: aan ? 'PUT' : 'DELETE' })
    if (!antwoord.ok) return
    setBewaard((oud) => {
      const nieuw = new Set(oud)
      if (aan) nieuw.add(id)
      else nieuw.delete(id)
      return nieuw
    })
  }

  const wisselSpotter = (id: string) => setFavorieteSpotters((huidig) => {
    const nieuw = wisselFavorieteSpotter(huidig, id)
    schrijfFavorieteSpotters(nieuw)
    return nieuw
  })

  return (
    <div className="content-wrapper">
      <PageMeta title={gekozen?.naam ?? 'Spots'} />
      <div className="d-flex align-items-baseline gap-3 mb-3">
        <h1 className="subheader-title mb-0">{gekozen?.naam ?? 'Alle spots'}</h1>
        {!bezig && <span className="text-muted">{opPagina.length > 0 ? `${zichtbaar.length.toLocaleString('nl-NL')} van ${spots.length.toLocaleString('nl-NL')} geladen spots` : `${totaal.toLocaleString('nl-NL')} spots`}</span>}
        {gekozen?.naam === 'Series' && serieAantallen && <span className="text-muted">{serieAantallen.uniek.toLocaleString('nl-NL')} unieke series · {serieAantallen.totaal.toLocaleString('nl-NL')} spots</span>}
        {q && (
          <Badge bg="primary">
            Zoeken: {q} <Link className="text-white ms-1" to={gekozen ? `/?categorie=${adres.get('categorie')}` : '/'} aria-label="Zoekterm wissen">✕</Link>
          </Badge>
        )}
      </div>

      <FilterBalk
        subfilters={subfilters}
        favorieteSpotters={adres.get('favorieteSpotters') === 'true'}
        alleenSeries={adres.get('alleenSeries') === 'true'}
        indeling={weergave.indeling}
        zetIndeling={(indeling) => {
          const nieuw = { ...weergave, indeling }
          schrijfWeergave(nieuw)
          setWeergave(nieuw)
        }}
        gegroepeerd={weergave.gegroepeerd}
        zetGegroepeerd={(gegroepeerd) => {
          const nieuw = { ...weergave, gegroepeerd }
          schrijfWeergave(nieuw)
          setWeergave(nieuw)
        }}
      />

      {fout && <Card body className="text-danger">{fout}</Card>}
      {!bezig && !fout && zichtbaar.length === 0 && <Card body>Geen spots gevonden.</Card>}

      {weergave.indeling === 'lijst' ? (
        zichtbaar.length > 0 && <SpotTabel spots={zichtbaar} info={info} bewaard={bewaard} favorieteSpotters={favorieteSpotters} sab={sab} wisselBewaard={wisselBewaard} wisselSpotter={wisselSpotter} weergave={weergave} zetWeergave={(nieuw) => { schrijfWeergave(nieuw); setWeergave(nieuw) }} />
      ) : (
        <div className="spotwand" style={{ '--hoogte': '22rem' } as CSSProperties}>
          {zichtbaar.map((spot) => (
            <SpotKaart key={spot.messageId} velden={weergave.kaartvelden} verborgenKnoppen={weergave.verborgenKnoppen} spot={spot} info={info[spot.messageId] ?? null} bewaard={bewaard.has(spot.messageId)} favorieteSpotter={spot.spotterId !== null && favorieteSpotters.includes(spot.spotterId)} sab={sab} wisselBewaard={wisselBewaard} wisselSpotter={wisselSpotter} />
          ))}
        </div>
      )}

      {/* onder het zoeken: wat er (nog) niet is op de wensenlijst zetten */}
      {q && !bezig && !meer && <Treffers stil leeg={!fout && zichtbaar.length === 0} tekst={q} soort={adres.get('categorie') === 'beeld' ? 'film' : adres.get('categorie') === 'series' ? 'serie' : ''} />}

      <div className="text-center my-3" ref={onderkant}>
        {bezig && <Spinner animation="border" variant="primary" role="status" />}
        {meer && <Button onClick={() => setPagina((p) => p + 1)}>Meer laden</Button>}
      </div>
    </div>
  )
}

export default SpotsPagina
