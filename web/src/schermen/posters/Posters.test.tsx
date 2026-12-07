import { render, screen, fireEvent, cleanup, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiFout } from '../../api/client'
import { Posters } from './Posters'
import { Detail } from '../detail/Detail'
import { SpotDetail } from '../detail/SpotDetail'
import { Speler } from '../speler/Speler'
import { leesRoute } from '../../onderdelen/route'
import { STANDAARD_WEERGAVE, type SpotWeergaveInstellingen } from './weergaveInstellingen'
afterEach(() => { cleanup(); localStorage.removeItem('nzbstreamer.spots.gegroepeerd'); localStorage.removeItem('nzbstreamer.weergave'); localStorage.removeItem('nzbstreamer.spots.sortering'); localStorage.removeItem('nzbstreamer.spots.subfilters.open'); window.location.hash = '#/' })
beforeEach(() => {
  window.location.hash = '#/'
  vi.restoreAllMocks()
  vi.spyOn(api, 'spotsSyncStatus').mockResolvedValue({ bezig: false, laatste: 1, hoogste: 1, spots: 1, nieuwLaatsteRonde: 0, laatsteRonde: null, fout: null })
  vi.spyOn(api, 'spotsBewaard').mockResolvedValue([])
  vi.spyOn(api, 'spotBewaren').mockResolvedValue()
  vi.spyOn(api, 'spotReacties').mockResolvedValue([])
  vi.spyOn(api, 'spotsInfo').mockResolvedValue([])
})

const spot = (messageId: string, titel: string, waardering: number | null = 7.5) => ({ messageId, titel, tag: '1080p', poster: 'Afzender', categorie: 0, subCats: ['z0'], grootte: 1_000_000_000, datum: new Date().toISOString(), spotterId: null, reacties: 3, waardering })
const spotGroep = (messageId: string, titel: string) => ({ ...spot(messageId, titel), groep: 'Dune|2021', versies: 4 })
const spotVolledig = (overrides: Partial<import('../../api/typen').SpotVolledig> = {}) => ({
  messageId: 'message-1@example.test', titel: 'Echte spot', beschrijving: 'Regel één\nRegel twee', tag: '1080p', poster: 'Spotter', website: 'https://example.test', categorie: 0, subCats: ['z0'], grootte: 2_000_000_000,
  bestandsnaam: 'release.mkv', nzb: ['article@example.test'], afbeelding: [], afbeeldingUrl: null, afbeeldingBreedte: null, afbeeldingHoogte: null,
  geverifieerd: true, spotterId: 'spotter-id', datum: new Date().toISOString(), ...overrides,
})

const toon = (ui: React.ReactNode) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{ui}</QueryClientProvider>)

describe('posters → detail → speler', () => {
  it('houdt het filterpaneel standaard dicht en onthoudt openen en sluiten', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)

    const knop = screen.getByRole('button', { name: 'Filters' })
    expect(knop).toHaveAttribute('aria-expanded', 'false')
    expect(screen.getByLabelText('Subfilteropties; Ctrl of Command selecteert meerdere')).toHaveAttribute('hidden')
    fireEvent.click(knop)
    expect(screen.getByRole('button', { name: 'Filters' })).toHaveAttribute('aria-expanded', 'true')
    expect(localStorage.getItem('nzbstreamer.spots.subfilters.open')).toBe('true')
    fireEvent.click(screen.getByRole('button', { name: 'Filters' }))
    expect(localStorage.getItem('nzbstreamer.spots.subfilters.open')).toBe('false')
  })

  it('toont het actieve aantal en laat een ingeklapte filterchip uitzetten', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: 'Filters' }))
    fireEvent.click(screen.getByRole('button', { name: 'Met reacties' }))

    const knop = await screen.findByRole('button', { name: 'Filters (1)' })
    fireEvent.click(knop)
    expect(await screen.findByRole('button', { name: 'Filter Met reacties verwijderen' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Filter Met reacties verwijderen' }))
    expect(await screen.findByRole('button', { name: 'Filters' })).toBeInTheDocument()
  })

  it('wist alle actieve subfilters met Alles wissen en groepeert opties', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: 'Filters' }))
    expect(screen.getByRole('group', { name: 'Overig' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Met reacties' }))
    fireEvent.click(screen.getByRole('button', { name: 'Populair (5+)' }), { ctrlKey: true })
    expect(await screen.findByRole('button', { name: 'Filters (2)' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Filters (2)' }))
    fireEvent.click(screen.getByRole('button', { name: 'Alles wissen' }))
    expect(await screen.findByRole('button', { name: 'Filters' })).toBeInTheDocument()
  })

  it('filtert op bewaarde spots in combinatie met zoeken en bewaart de filter in de route', async () => {
    const ophalen = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.change(screen.getByRole('searchbox', { name: 'Zoekterm' }), { target: { value: 'Dune' } })
    fireEvent.click(screen.getByRole('button', { name: '★ Bewaard' }))
    await waitFor(() => expect(ophalen.mock.calls.at(-1)?.[0]).toMatchObject({ q: 'Dune', bewaard: true }))
    expect(window.location.hash).toContain('bewaard=true')
  })

  it('toont uitleg voor een lege watchlist', async () => {
    window.location.hash = '#/?bewaard=true'
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    expect(await screen.findByText('Nog niets bewaard. Klik op ☆ bij een spot.')).toBeInTheDocument()
  })

  it('zet een mislukte watchlistwijziging terug en toont de API-fout', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('msg/a', 'Watchspot')] })
    vi.spyOn(api, 'spotBewaren').mockRejectedValue(new ApiFout(500, 'Opslaan mislukt.'))
    toon(<Posters />)
    const knop = await screen.findByRole('button', { name: 'Aan watchlist toevoegen' })
    fireEvent.click(knop)
    expect(await screen.findByRole('alert')).toHaveTextContent('Opslaan mislukt.')
    expect(await screen.findByRole('button', { name: 'Aan watchlist toevoegen' })).toHaveAttribute('aria-pressed', 'false')
  })

  it('zoekt op spotter en sorteert met routeparameters', async () => {
    const ophalen = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.change(screen.getByRole('combobox', { name: 'Zoeken in' }), { target: { value: 'spotter' } })
    fireEvent.change(screen.getByRole('searchbox', { name: 'Zoekterm' }), { target: { value: 'MisterX' } })
    fireEvent.change(screen.getByRole('combobox', { name: 'Sorteren' }), { target: { value: 'score-asc' } })
    await waitFor(() => expect(ophalen.mock.calls.at(-1)?.[0]).toMatchObject({ q: 'MisterX', veld: 'spotter', sorteer: 'score', oplopend: true, pagina: 1 }))
    expect(window.location.hash).toContain('veld=spotter')
    expect(window.location.hash).toContain('sorteer=score')
    expect(localStorage.getItem('nzbstreamer.spots.sortering')).toBe('score:asc')
  })

  it('stuurt een jaarbereik als jaarparameter en herstelt routekeuzes', async () => {
    window.location.hash = '#/?veld=jaar&jaar=2005-2010&sorteer=titel&oplopend=true'
    const ophalen = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    expect(await screen.findByDisplayValue('2005-2010')).toBeInTheDocument()
    await waitFor(() => expect(ophalen.mock.calls.at(-1)?.[0]).toMatchObject({ jaar: '2005-2010', sorteer: 'titel', oplopend: true, pagina: 1 }))
    expect(ophalen.mock.calls.at(-1)?.[0]).not.toHaveProperty('q')
  })

  it('toont spots uit de API', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('msg-1', 'Echte film')] })
    const { container } = toon(<Posters />)
    expect(await screen.findByRole('button', { name: 'Echte film' })).toBeInTheDocument()
    expect(screen.getByText('Afzender')).toBeInTheDocument()
    expect(screen.getByText('💬 3')).toBeInTheDocument()
    expect(screen.getByText('★ 7,5')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Originele afbeelding openen' })).toHaveAttribute('href', '/api/spots/msg-1/afbeelding')
    expect(container.querySelector('img')).toHaveAttribute('src', '/api/spots/msg-1/afbeelding?breedte=200')
  })

  it('gebruikt de TMDB-poster bij een spot en vraagt metadata per pagina op', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('tmdb-1', 'Film')] })
    const info = { tmdbId: 7, soort: 'film' as const, titel: 'Film', jaar: 2020, overzicht: null, poster: 'https://image.tmdb.org/t/p/w342/poster.jpg', achtergrond: null, imdbId: null, waardering: null, stemmen: null, genres: [] }
    const ophalen = vi.spyOn(api, 'spotsInfo').mockResolvedValue([{ messageId: 'tmdb-1', info }])
    const { container } = toon(<Posters />)
    await waitFor(() => expect(container.querySelector('img')).toHaveAttribute('src', info.poster!))
    expect(ophalen).toHaveBeenCalledWith(['tmdb-1'])
  })

  it('valt terug op de spotafbeelding als TMDB geen info heeft', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('tmdb-null', 'Spotafbeelding')] })
    vi.spyOn(api, 'spotsInfo').mockResolvedValue([{ messageId: 'tmdb-null', info: null }])
    const { container } = toon(<Posters />)
    await waitFor(() => expect(container.querySelector('img')).toHaveAttribute('src', '/api/spots/tmdb-null/afbeelding?breedte=200'))
  })

  it('stuurt de zoekterm na debounce naar de spots-API', async () => {
    const spots = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Alles/ }))
    fireEvent.change(screen.getByLabelText('Zoekterm'), { target: { value: 'spid' } })
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ q: 'spid' })), { timeout: 1000 })
  })

  it('stuurt de Spotnet-categorie en subcategorie mee', async () => {
    const spots = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Series/ }))
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ categorie: 0, sub: 'z1' })))
  })

  it('verbergt uitgezette hoofdcategorieën en sluit verborgen subcategorieën lokaal uit', async () => {
    const voorkeur: SpotWeergaveInstellingen = { ...STANDAARD_WEERGAVE, hoofdcategorieen: { ...STANDAARD_WEERGAVE.hoofdcategorieen, geluid: false }, subcategorieen: { ...STANDAARD_WEERGAVE.subcategorieen, erotiek: false } }
    localStorage.setItem('nzbstreamer.weergave', JSON.stringify(voorkeur))
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 3, spots: [
      { ...spot('film-z0', 'Zichtbare film'), categorie: 0, subCats: ['z0'] },
      { ...spot('erotiek-z3', 'Verborgen erotiek'), categorie: 0, subCats: ['z3'] },
      { ...spot('muziek', 'Verborgen muziek'), categorie: 1, subCats: [] },
    ] })
    toon(<Posters />)
    expect(await screen.findByRole('button', { name: 'Zichtbare film' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Verborgen erotiek' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Verborgen muziek' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Muziek' })).not.toBeInTheDocument()
    expect(screen.getByText('ongeveer 3 spots')).toBeInTheDocument()
  })

  it('stuurt paginaformaat en groeperingsvoorkeur mee en kiest lijstweergave', async () => {
    const voorkeur: SpotWeergaveInstellingen = { ...STANDAARD_WEERGAVE, indeling: 'lijst', perPagina: 25, gegroepeerd: false }
    localStorage.setItem('nzbstreamer.weergave', JSON.stringify(voorkeur))
    const ophalen = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('rij-1', 'Lijstfilm')] })
    const { container } = toon(<Posters />)
    expect(await screen.findByRole('button', { name: 'Lijstfilm' })).toBeInTheDocument()
    await waitFor(() => expect(ophalen.mock.calls.at(-1)?.[0]).toMatchObject({ perPagina: 25 }))
    expect(ophalen.mock.calls.at(-1)?.[0]).not.toHaveProperty('gegroepeerd')
    expect(container.querySelector('ul')?.className).toContain('lijstWeergave')
  })

  it('verbergt kaartvelden die in de weergave-instellingen zijn uitgezet', async () => {
    localStorage.setItem('nzbstreamer.weergave', JSON.stringify({ ...STANDAARD_WEERGAVE, kaartvelden: { imdb: false, reacties: false, grootte: false, afzender: false, datum: false } }))
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('kaart', 'Kaart zonder details')] })
    toon(<Posters />)
    expect(await screen.findByRole('button', { name: 'Kaart zonder details' })).toBeInTheDocument()
    expect(screen.queryByText('💬 3')).not.toBeInTheDocument()
    expect(screen.queryByText('★ 7,5')).not.toBeInTheDocument()
    expect(screen.queryByText('953.7 MB')).not.toBeInTheDocument()
    expect(screen.queryByText('Afzender')).not.toBeInTheDocument()
  })

  it('laadt de volgende pagina bij Meer laden', async () => {
    const spots = vi.spyOn(api, 'spots').mockImplementation(async vraag => ({ totaal: 51, spots: vraag?.pagina === 1 ? [spot('1', 'Eerste')] : [spot('51', 'Volgende')] }))
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Alles/ }))
    expect(await screen.findByRole('button', { name: 'Eerste' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Meer laden' }))
    expect(await screen.findByRole('button', { name: 'Volgende' })).toBeInTheDocument()
    expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ pagina: 2 }))
  })

  it('toont uitleg wanneer de spotdatabase leeg is', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Alles/ }))
    expect(await screen.findByText(/Nog geen spots — eerste keer ophalen duurt enkele minuten/)).toBeInTheDocument()
  })

  it('detail toont releases met afspeelknop', async () => {
    toon(<Detail id="f6" />)
    expect(await screen.findByText(/Sterrenstof/, { selector: 'h2' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Afspelen/ })).toBeInTheDocument()
    expect(screen.getAllByRole('tab')).toHaveLength(3)
  })

  it('speler toont de echte stream direct met laadstatus', async () => {
    toon(<Speler releaseId="f6-a" />)
    expect(await screen.findByText('Laden…')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Open in VLC' })).toBeInTheDocument()
  })

  it('routes worden goed gelezen', () => {
    expect(leesRoute('#/film/f3')).toEqual({ scherm: 'detail', id: 'f3' })
    expect(leesRoute('#/detail/msg%40example.test')).toEqual({ scherm: 'detail', id: 'msg@example.test' })
    expect(leesRoute('#/?poster=Naam%20Test')).toEqual({ scherm: 'posters', poster: 'Naam Test' })
    expect(leesRoute('#/afspelen/f3-a')).toEqual({ scherm: 'speler', releaseId: 'f3-a' })
    expect(leesRoute('#/status')).toEqual({ scherm: 'status' })
    expect(leesRoute('')).toEqual({ scherm: 'posters' })
  })
})

describe('sneltoetsen posterlijst', () => {
  it('slash focust zoeken en Escape leegt en sluit het zoekveld', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    const zoek = screen.getByRole('searchbox', { name: 'Zoekterm' })
    fireEvent.keyDown(window, { key: '/' })
    expect(zoek).toHaveFocus()
    fireEvent.change(zoek, { target: { value: 'Dune' } })
    fireEvent.keyDown(zoek, { key: 'Escape' })
    expect(zoek).toHaveValue('')
    expect(zoek).not.toHaveFocus()
  })

  it('pijltje focust de volgende kaart en Enter opent die', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 2, spots: [spot('kaart-a', 'Film A'), spot('kaart-b', 'Film B')] })
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
      const index = this.tagName === 'LI' ? [...(this.parentElement?.children ?? [])].indexOf(this) : -1
      return { x: index * 250, y: 0, left: index * 250, top: 0, right: index * 250 + 200, bottom: 300, width: 200, height: 300, toJSON: () => ({}) }
    })
    toon(<Posters />)
    const lijst = await screen.findByRole('list', { name: 'Spots' })
    const eerste = await screen.findByRole('button', { name: 'Open Film A' })
    const tweede = screen.getByRole('button', { name: 'Open Film B' })
    eerste.focus()
    fireEvent.keyDown(eerste, { key: 'ArrowRight' })
    expect(tweede).toHaveFocus()
    fireEvent.keyDown(tweede, { key: 'Enter' })
    await waitFor(() => expect(window.location.hash).toBe('#/detail/kaart-b'))
    expect(lijst).toBeInTheDocument()
  })
})

describe('echte spotdetails', () => {
  it('verbergt onbekende Spotnet-codes en houdt herkenbare subcategorieën leesbaar', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig({ subCats: ['z1', 'a9', 'b4', 'c10', 'd11'] }))
    toon(<SpotDetail id="message-1@example.test" />)

    expect(await screen.findByText('Serie')).toBeInTheDocument()
    for (const code of ['A9', 'B4', 'C10', 'D11']) expect(screen.queryByText(code)).not.toBeInTheDocument()
  })

  it('klapt een lange beschrijving in en uit met Meer tonen', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig({ beschrijving: 'Lange tekst. '.repeat(100) }))
    toon(<SpotDetail id="message-1@example.test" />)

    const meer = await screen.findByRole('button', { name: 'Meer tonen' })
    expect(meer).toHaveAttribute('aria-expanded', 'false')
    fireEvent.click(meer)
    expect(screen.getByRole('button', { name: 'Minder tonen' })).toHaveAttribute('aria-expanded', 'true')
  })

  it('toont een trailer als gewone externe link wanneer TMDB een trailer heeft', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    vi.spyOn(api, 'spotsInfo').mockResolvedValue([{ messageId: 'message-1@example.test', info: {
      tmdbId: 42, soort: 'film', titel: 'Film', jaar: 2022, overzicht: null, poster: null, trailer: 'https://www.youtube.com/watch?v=abc123', achtergrond: null, imdbId: null, waardering: null, stemmen: null, genres: [],
    } }])
    toon(<SpotDetail id="message-1@example.test" />)

    const trailer = await screen.findByRole('link', { name: '▶ Trailer' })
    expect(trailer).toHaveAttribute('href', 'https://www.youtube.com/watch?v=abc123')
    expect(trailer).toHaveAttribute('target', '_blank')
    expect(trailer).toHaveAttribute('rel', 'noopener noreferrer')
    expect(document.querySelector('iframe')).toBeNull()
  })

  it('toont geen trailerlink als TMDB geen trailer heeft', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    vi.spyOn(api, 'spotsInfo').mockResolvedValue([{ messageId: 'message-1@example.test', info: {
      tmdbId: 42, soort: 'film', titel: 'Film', jaar: 2022, overzicht: null, poster: null, trailer: null, achtergrond: null, imdbId: null, waardering: null, stemmen: null, genres: [],
    } }])
    toon(<SpotDetail id="message-1@example.test" />)

    await screen.findByRole('region', { name: 'Filminformatie' })
    expect(screen.queryByRole('link', { name: '▶ Trailer' })).not.toBeInTheDocument()
  })

  it('toont TMDB-informatie en alleen met imdbId een IMDb-link', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    vi.spyOn(api, 'spotsInfo').mockResolvedValue([{ messageId: 'message-1@example.test', info: {
      tmdbId: 42, soort: 'film', titel: 'TMDB-titel', jaar: 2022, overzicht: 'Filmbeschrijving', poster: null, achtergrond: 'https://image.tmdb.org/t/p/w1280/backdrop.jpg', imdbId: 'tt1234567', waardering: 8.4, stemmen: 1250, genres: ['Drama', 'Mysterie'],
    } }])
    const { container } = toon(<SpotDetail id="message-1@example.test" />)
    expect(await screen.findByText('TMDB-titel', { selector: 'h2' })).toBeInTheDocument()
    expect(screen.getByText('TMDB-titel', { selector: 'h2' })).toHaveTextContent('TMDB-titel (2022)')
    expect(screen.getByText('Filmbeschrijving')).toBeInTheDocument()
    expect(screen.getByText('Genres: Drama, Mysterie')).toBeInTheDocument()
    const imdb = screen.getByRole('link', { name: 'IMDb ↗' })
    expect(imdb).toHaveAttribute('href', 'https://www.imdb.com/title/tt1234567/')
    expect(imdb).toHaveAttribute('rel', 'noreferrer')
    expect(imdb).toHaveAttribute('target', '_blank')
    expect(container.querySelector('header')).toHaveStyle({ backgroundImage: expect.stringContaining('backdrop.jpg') })
  })

  it('toont geen IMDb-link als TMDB geen imdbId heeft', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    vi.spyOn(api, 'spotsInfo').mockResolvedValue([{ messageId: 'message-1@example.test', info: {
      tmdbId: 42, soort: 'serie', titel: 'Serie', jaar: null, overzicht: null, poster: null, achtergrond: null, imdbId: null, waardering: null, stemmen: null, genres: [],
    } }])
    toon(<SpotDetail id="message-1@example.test" />)
    expect(await screen.findByRole('heading', { name: 'Serie' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'IMDb ↗' })).not.toBeInTheDocument()
  })

  it('toont spotgegevens en beschrijving veilig als tekst', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig({ beschrijving: '<script>window.spotXss = true</script>' }))
    const { container } = toon(<SpotDetail id="message-1@example.test" />)
    expect(await screen.findByRole('heading', { name: 'Echte spot' })).toBeInTheDocument()
    expect(screen.getByText('<script>window.spotXss = true</script>')).toBeInTheDocument()
    expect(container.querySelector('script')).toBeNull()
    expect(screen.getByText(/Spotter-id: spotter-id/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Website ↗' })).toHaveAttribute('rel', 'noopener noreferrer')
  })

  it('maakt na Afspelen een NZB en navigeert naar de speler', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    vi.spyOn(api, 'spotNzb').mockResolvedValue({ id: 'nzb-123', bestanden: [], video: 'release.mkv', wachtwoord: false })
    toon(<SpotDetail id="message-1@example.test" />)
    fireEvent.click(await screen.findByRole('button', { name: '▶ Afspelen' }))
    await waitFor(() => expect(window.location.hash).toBe('#/afspelen/nzb-123?titel=Echte+spot'))
    expect(api.spotNzb).toHaveBeenCalledWith('message-1@example.test')
  })

  it('toont de servermelding bij een 502', async () => {
    vi.spyOn(api, 'spot').mockRejectedValue(new ApiFout(502, 'Newsserver: artikel is niet beschikbaar'))
    toon(<SpotDetail id="message-1@example.test" />)
    expect(await screen.findByRole('alert')).toHaveTextContent('Newsserver: artikel is niet beschikbaar')
  })

  it('laadt een externe afbeelding pas na een expliciete klik', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig({ afbeeldingUrl: 'https://images.example.test/poster.jpg' }))
    toon(<SpotDetail id="message-1@example.test" />)
    expect(await screen.findByRole('button', { name: 'Externe afbeelding tonen' })).toBeInTheDocument()
    expect(document.querySelector('img[src="https://images.example.test/poster.jpg"]')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Externe afbeelding tonen' }))
    expect(await screen.findByRole('img', { name: 'Afbeelding: Echte spot' })).toHaveAttribute('src', 'https://images.example.test/poster.jpg')
  })

  it('vraagt bevestiging, stuurt de blokkade en gaat terug naar de spotlijst', async () => {
    const blokkeren = vi.spyOn(api, 'spotterBlokkeren').mockResolvedValue()
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    toon(<SpotDetail id="message-1@example.test" />)
    fireEvent.click(await screen.findByRole('button', { name: 'Blokkeer spotter' }))
    expect(await screen.findByText('Alle spots en reacties van Spotter (spotter-id) verbergen?')).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Reden (optioneel)'), { target: { value: 'spam' } })
    fireEvent.click(screen.getByRole('button', { name: 'Bevestig blokkeren' }))
    await waitFor(() => expect(blokkeren).toHaveBeenCalledWith({ spotterId: 'spotter-id', poster: 'Spotter', reden: 'spam' }))
    await waitFor(() => expect(window.location.hash).toBe('#/'))
  })

  it('toont geen blokkeerknop zonder spotter-id', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig({ spotterId: null }))
    toon(<SpotDetail id="message-1@example.test" />)
    expect(await screen.findByRole('heading', { name: 'Echte spot' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Blokkeer spotter' })).toBeNull()
  })

  it('toont reactieblokkade voor reacties met spotter-id', async () => {
    const blokkeren = vi.spyOn(api, 'spotterBlokkeren').mockResolvedValue()
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    vi.spyOn(api, 'spotReacties').mockResolvedValue([{ messageId: 'reply-1', poster: 'Reageerder', datum: new Date().toISOString(), waardering: 1, tekst: 'rommel', geverifieerd: true, spotterId: 'reply-key' }])
    toon(<SpotDetail id="message-1@example.test" />)
    fireEvent.click(await screen.findByRole('button', { name: 'Blokkeer' }))
    fireEvent.click(screen.getByRole('button', { name: 'Bevestig blokkeren' }))
    await waitFor(() => expect(blokkeren).toHaveBeenCalledWith({ spotterId: 'reply-key', poster: 'Reageerder' }))
    expect(await screen.findByText('Reacties')).toBeInTheDocument()
  })

  it('toont een 422-melding als waarschuwing en biedt terugkeer naar de lijst', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    vi.spyOn(api, 'spotNzb').mockRejectedValue(new ApiFout(422, 'Deze spot bevat een programma (.exe e.d.) en is verborgen.'))
    toon(<SpotDetail id="message-1@example.test" />)
    fireEvent.click(await screen.findByRole('button', { name: '▶ Afspelen' }))
    const melding = await screen.findByText('Deze spot bevat een programma (.exe e.d.) en is verborgen.')
    expect(melding.parentElement).toHaveAttribute('role', 'status')
    expect(screen.queryByRole('alert')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Terug naar spotlijst' }))
    await waitFor(() => expect(window.location.hash).toBe('#/'))
  })

  it('linkt naar de spotlijst met exacte afzenderfilter', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig({ poster: 'A & B' }))
    toon(<SpotDetail id="message-1@example.test" />)
    fireEvent.click(await screen.findByRole('link', { name: 'Alle spots van A & B' }))
    expect(window.location.hash).toBe('#/?poster=A%20%26%20B')
    const route = leesRoute(window.location.hash)
    cleanup()
    const spots = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters poster={route.scherm === 'posters' ? route.poster : undefined} />)
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ poster: 'A & B' })))
  })

  it('haalt de afzender uit de API-vraag met de verwijderknop', async () => {
    const spots = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters poster="SpamPoster" />)
    expect(await screen.findByText('Geen spots van SpamPoster gevonden.')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Afzenderfilter wissen' }))
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.not.objectContaining({ poster: 'SpamPoster' })))
    expect(screen.queryByText('Afzender: SpamPoster')).toBeNull()
  })

  it('verbergt de ster als er geen waardering is', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('msg-null', 'Geen waardering', null)] })
    toon(<Posters />)
    expect(await screen.findByRole('button', { name: 'Geen waardering' })).toBeInTheDocument()
    expect(screen.getByText('💬 3')).toBeInTheDocument()
    expect(screen.queryByText(/IMDb ★/)).toBeNull()
  })

  it('groepeert standaard, toont versieaantal en onthoudt de schakelaar', async () => {
    const spots = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spotGroep('msg-group', 'Dune')] })
    toon(<Posters />)
    expect(await screen.findByText('4 versies')).toBeInTheDocument()
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ gegroepeerd: true })))
    const schakelaar = screen.getByRole('checkbox', { name: 'Versies samenvoegen' })
    expect(schakelaar).toBeChecked()
    fireEvent.click(schakelaar)
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.not.objectContaining({ gegroepeerd: true })))
    expect(JSON.parse(localStorage.getItem('nzbstreamer.weergave')!).gegroepeerd).toBe(false)
    cleanup()
    toon(<Posters />)
    expect(await screen.findByRole('checkbox', { name: 'Versies samenvoegen' })).not.toBeChecked()
  })

  it('vraagt de beste release op en opent die spot', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spotGroep('clicked-id', 'Dune')] })
    const beste = vi.spyOn(api, 'spotBeste').mockResolvedValue(spotGroep('best-id', 'Dune'))
    toon(<Posters />)
    fireEvent.click(await screen.findByRole('button', { name: 'Dune' }))
    await waitFor(() => expect(beste).toHaveBeenCalledWith('Dune|2021'))
    await waitFor(() => expect(leesRoute(window.location.hash)).toMatchObject({ scherm: 'detail', id: 'best-id', groep: 'Dune|2021', versies: 4 }))
  })

  it('op 404 opent de aangeklikte versie en toont de servermelding', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spotGroep('clicked-id', 'Dune')] })
    vi.spyOn(api, 'spotBeste').mockRejectedValue(new ApiFout(404, 'Geen release past bij de voorkeur.'))
    toon(<Posters />)
    fireEvent.click(await screen.findByRole('button', { name: 'Dune' }))
    await waitFor(() => expect(leesRoute(window.location.hash)).toMatchObject({ scherm: 'detail', id: 'clicked-id', melding: 'Geen release past bij de voorkeur.' }))
    const route = leesRoute(window.location.hash)
    cleanup()
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    toon(<SpotDetail id={route.scherm === 'detail' ? route.id : ''} melding={route.scherm === 'detail' ? route.melding : undefined} />)
    const foutmelding = await screen.findByText('Geen release past bij de voorkeur.')
    expect(foutmelding.parentElement).toHaveAttribute('role', 'status')
  })

  it('toont groepsversies en opent een aangeklikte andere versie', async () => {
    vi.spyOn(api, 'spot').mockResolvedValue(spotVolledig())
    const versies = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 2, spots: [spotGroep('message-1@example.test', 'Huidige titel'), spotGroep('other-id', 'Andere versie')] })
    toon(<SpotDetail id="message-1@example.test" groep="Dune|2021" versies={4} />)
    expect(await screen.findByText(/Huidige versie/)).toBeInTheDocument()
    fireEvent.click(await screen.findByRole('button', { name: 'Andere versie' }))
    expect(versies).toHaveBeenCalledWith({ groep: 'Dune|2021', perPagina: 50 })
    await waitFor(() => expect(leesRoute(window.location.hash)).toMatchObject({ scherm: 'detail', id: 'other-id', groep: 'Dune|2021' }))
  })
})

describe('detail', () => {
  it('toont wachtwoord, versies en bestanden', async () => {
    toon(<Detail id="f3" />)                        // nr 3: heeft een wachtwoord
    expect(await screen.findByText('nep3Ww')).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /GB|MB/ }).length).toBeGreaterThanOrEqual(2)
    fireEvent.click(screen.getByRole('tab', { name: /Bestanden/ }))
    expect(screen.getByText(/part01\.rar/)).toBeInTheDocument()
  })
})

describe('detail extra', () => {
  it('reactie plaatsen en citeren', async () => {
    toon(<Detail id="f2" />)                        // nr 2: twee reacties
    const citeer = await screen.findAllByRole('button', { name: /Citeer/ })
    fireEvent.click(citeer[0])
    expect((screen.getByLabelText('Reactie') as HTMLTextAreaElement).value).toMatch(/schreef:\n> /)
    fireEvent.click(screen.getByRole('button', { name: 'Plaatsen' }))
    expect(await screen.findByText(/Reacties \(3\)/)).toBeInTheDocument()
  })
  it('lange reactie wordt ingekort met uitklapknop', async () => {
    toon(<Detail id="f3" />)
    expect(await screen.findByRole('button', { name: /Toon volledige reactie/ })).toBeInTheDocument()
  })
  it('watchlist-ster wisselt', async () => {
    let ids: string[] = []
    vi.spyOn(api, 'spotsBewaard').mockImplementation(async () => ids)
    vi.spyOn(api, 'spotBewaren').mockImplementation(async (id, bewaren) => { ids = bewaren ? [id, ...ids] : ids.filter(item => item !== id) })
    toon(<Detail id="f1" />)
    const ster = await screen.findByRole('button', { name: 'Aan watchlist toevoegen' })
    await waitFor(() => expect(ster).toBeEnabled())
    fireEvent.click(ster)
    expect(await screen.findByRole('button', { name: 'Van watchlist verwijderen' })).toHaveAttribute('aria-pressed', 'true')
  })
})

describe('TMDB niet beschikbaar', () => {
  it('valt bij HTTP 503 stil terug op spotafbeeldingen zonder opnieuw te proberen', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('tmdb-503', 'Terugval')] })
    const info = vi.spyOn(api, 'spotsInfo').mockRejectedValue(new ApiFout(503, 'Posters uitgeschakeld.'))
    const { container } = toon(<Posters />)
    await waitFor(() => expect(container.querySelector('img')).toHaveAttribute('src', '/api/spots/tmdb-503/afbeelding?breedte=200'))
    expect(info).toHaveBeenCalledTimes(1)
    cleanup()
    toon(<Posters />)
    expect(await screen.findByRole('button', { name: 'Terugval' })).toBeInTheDocument()
    expect(info).toHaveBeenCalledTimes(1)
  })
})
