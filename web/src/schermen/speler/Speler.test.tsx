import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { Speler } from './Speler'
import { leesRoute } from '../../onderdelen/route'
import type { SpelerContext } from '../../onderdelen/route'

describe('wachtwoord in de speler', () => {
  let fetchMock: ReturnType<typeof vi.fn>

  beforeEach(() => {
    fetchMock = vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      const fout = url.includes('?wachtwoord=')
        ? { melding: 'Het wachtwoord klopt niet.', wachtwoordNodig: true }
        : { melding: 'Dit archief heeft een wachtwoord.', wachtwoordNodig: true }
      return {
        ok: url.includes('/api/nzb/') && !url.endsWith('/beschikbaarheid'),
        status: url.endsWith('/beschikbaarheid') ? 404 : 200,
        json: async () => url.includes('/api/nzb/') && !url.endsWith('/beschikbaarheid')
          ? { id: 'release-1', bestanden: [], video: null, wachtwoord: false }
          : fout,
      }
    })
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => { cleanup(); vi.unstubAllGlobals() })

  async function vraagWachtwoord() {
    const video = render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="release-1" /></QueryClientProvider>).container.querySelector('video')!
    fireEvent.error(video)
    expect(await screen.findByLabelText(/Dit archief heeft een wachtwoord/)).toBeInTheDocument()
    return video
  }

  it('vraagt om een wachtwoord als de server dat nodig heeft', async () => {
    await vraagWachtwoord()
    expect(screen.getByRole('button', { name: 'Afspelen' })).toBeDisabled()
  })

  it('zet het wachtwoord in de video- en VLC-stream-URL', async () => {
    await vraagWachtwoord()
    fireEvent.change(screen.getByLabelText(/Dit archief heeft een wachtwoord/), { target: { value: 'geheim woord' } })
    fireEvent.click(screen.getByRole('button', { name: 'Afspelen' }))

    await waitFor(() => expect(document.querySelector('video')).toHaveAttribute('src', '/api/stream/release-1?wachtwoord=geheim%20woord'))
    expect(await screen.findByText('Speel eerst kort af, dan werkt het adres ook in VLC.')).toBeInTheDocument()
    const writeText = vi.fn().mockResolvedValue(undefined)
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } })
    fireEvent.click(screen.getByRole('button', { name: 'Kopieer streamadres' }))
    await waitFor(() => expect(writeText).toHaveBeenCalledWith('http://localhost:3000/api/stream/release-1'))
    expect(writeText.mock.calls[0][0]).not.toContain('wachtwoord')
  })

  it('toont een fout wachtwoord en leegt het invoerveld', async () => {
    await vraagWachtwoord()
    const invoer = screen.getByLabelText(/Dit archief heeft een wachtwoord/)
    fireEvent.change(invoer, { target: { value: 'fout' } })
    fireEvent.click(screen.getByRole('button', { name: 'Afspelen' }))
    fireEvent.error(document.querySelector('video')!)

    expect(await screen.findByRole('alert')).toHaveTextContent('Het wachtwoord klopt niet.')
    expect(screen.getByLabelText(/Dit archief heeft een wachtwoord/)).toHaveValue('')
  })
})

describe('weergave en externe speler', () => {
  beforeEach(() => { localStorage.clear(); window.location.hash = '' })
  afterEach(() => { cleanup(); vi.unstubAllGlobals(); localStorage.clear(); window.location.hash = '' })

  function renderPlayer() {
    return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="film/id" /></QueryClientProvider>)
  }

  it('opent de spelerroute in een nieuw venster of tabblad', () => {
    const open = vi.spyOn(window, 'open').mockReturnValue(null)
    renderPlayer()
    fireEvent.change(screen.getByLabelText('Weergave speler'), { target: { value: 'venster' } })
    expect(open).toHaveBeenCalledWith('http://localhost:3000/speler/film%2Fid', '_blank', 'popup,width=1100,height=760')
    fireEvent.change(screen.getByLabelText('Weergave speler'), { target: { value: 'tabblad' } })
    expect(open).toHaveBeenLastCalledWith('http://localhost:3000/speler/film%2Fid', '_blank', undefined)
    open.mockRestore()
  })

  it('opent een pop-up die met Escape sluit en de video pauzeert', async () => {
    renderPlayer()
    fireEvent.change(screen.getByLabelText('Weergave speler'), { target: { value: 'popup' } })
    const video = screen.getByRole('dialog').querySelector('video')!
    const pause = vi.spyOn(video, 'pause').mockImplementation(() => {})
    fireEvent.keyDown(window, { key: 'Escape' })
    expect(pause).toHaveBeenCalled()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Pop-up opnieuw openen' })).toHaveFocus())
  })

  it('biedt een absoluut VLC-adres zonder wachtwoord aan', () => {
    renderPlayer()
    const link = screen.getByRole('link', { name: 'Open in VLC' })
    expect(link).toHaveAttribute('href', 'vlc://http://localhost:3000/api/stream/film%2Fid')
    expect(link.getAttribute('href')).not.toContain('wachtwoord')
  })

  it('leest de losse spelerroute voor een nieuw venster of tabblad', () => {
    expect(leesRoute('', '/speler/film%2Fid')).toEqual({ scherm: 'speler', releaseId: 'film/id', los: true })
  })
})

describe('eerst downloaden, dan afspelen', () => {
  let fetchMock: ReturnType<typeof vi.fn>
  let eindStatus: { fase: string; procent: number; melding: string | null; wachtwoordNodig: boolean; video: string | null; grootte: number }
  let verwijdering = false

  beforeEach(() => {
    eindStatus = { fase: 'downloaden', procent: 42, melding: null, wachtwoordNodig: false, video: null, grootte: 0 }
    verwijdering = false
    fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      const method = init?.method ?? 'GET'
      if (url.endsWith('/beschikbaarheid')) return { ok: false, status: 404, json: async () => ({}) }
      if (url.includes('/api/nzb/')) return { ok: true, status: 200, json: async () => ({ id: 'release-1', bestanden: [], video: null, wachtwoord: false }) }
      if (url.includes('/api/download/')) {
        if (method === 'DELETE') { verwijdering = true; return { ok: true, status: 204, json: async () => ({}) } }
        if (method === 'POST') return { ok: true, status: 202, json: async () => eindStatus }
        return { ok: false, status: 404, json: async () => ({}) }
      }
      return { ok: false, status: 409, json: async () => ({ melding: 'Dit RAR-bestand is gecomprimeerd.' }) }
    })
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => { cleanup(); vi.unstubAllGlobals(); window.location.hash = '' })

  function renderPlayer() {
    return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="release-1" /></QueryClientProvider>)
  }

  async function beginDownload() {
    renderPlayer()
    fireEvent.error(document.querySelector('video')!)
    fireEvent.click(await screen.findByRole('button', { name: /Eerst downloaden/ }))
  }

  it('biedt downloaden aan als streamen 409 teruggeeft', async () => {
    renderPlayer()
    fireEvent.error(document.querySelector('video')!)
    expect(await screen.findByRole('button', { name: /Eerst downloaden/ })).toBeInTheDocument()
  })

  it('toont de fase en voortgang van de download', async () => {
    await beginDownload()
    expect(await screen.findByText('Downloaden… 42%')).toBeInTheDocument()
    expect(screen.getByRole('progressbar')).toHaveAttribute('value', '42')
  })

  it('speelt de gedownloade video af en verwijdert de download', async () => {
    eindStatus = { fase: 'klaar', procent: 100, melding: null, wachtwoordNodig: false, video: 'film.mkv', grootte: 1234 }
    await beginDownload()
    await waitFor(() => expect(document.querySelector('video')).toHaveAttribute('src', '/api/download/release-1/stream'))
    fireEvent.click(screen.getByRole('button', { name: /Download verwijderen/ }))
    await waitFor(() => expect(verwijdering).toBe(true))
  })
})

describe('te weinig schijfruimte', () => {
  let fetchMock: ReturnType<typeof vi.fn>
  const alternatief = { messageId: 'spot-kleiner', titel: 'Film kleiner', tag: '', poster: '', categorie: 1, subCats: [], grootte: 5 * 1024 ** 3, datum: '', spotterId: null }
  let gekozenAlternatief: typeof alternatief | null = alternatief

  beforeEach(() => {
    gekozenAlternatief = alternatief
    fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      const method = init?.method ?? 'GET'
      if (url.endsWith('/beschikbaarheid')) return { ok: false, status: 404, json: async () => ({}) }
      if (url.includes('/api/nzb/')) return { ok: true, status: 200, json: async () => ({ id: 'release-1', bestanden: [], video: null, wachtwoord: false }) }
      if (url === '/api/download/release-kleiner' && method === 'POST') return { ok: true, status: 202, json: async () => ({ fase: 'downloaden', procent: 0, melding: null, wachtwoordNodig: false, video: null, grootte: 0 }) }
      if (url.includes('/api/download/') && method === 'POST') return { ok: false, status: 507, json: async () => ({ melding: 'Onvoldoende schijfruimte.', nodig: 10 * 1024 ** 3, vrij: 3 * 1024 ** 3, alternatief: gekozenAlternatief }) }
      if (url.includes('/api/download/')) return { ok: false, status: 404, json: async () => ({}) }
      if (url.includes('/api/spots/spot-kleiner/nzb') && method === 'POST') return { ok: true, status: 200, json: async () => ({ id: 'release-kleiner', bestanden: [], video: null, wachtwoord: false }) }
      return { ok: false, status: 409, json: async () => ({ melding: 'Gecomprimeerd bestand.' }) }
    })
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => { cleanup(); vi.unstubAllGlobals(); window.location.hash = '' })

  function renderPlayer() {
    return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="release-1" /></QueryClientProvider>)
  }

  async function triggerRuimtegebrek() {
    renderPlayer()
    fireEvent.error(document.querySelector('video')!)
    fireEvent.click(await screen.findByRole('button', { name: /Eerst downloaden/ }))
    expect(await screen.findByText(/Onvoldoende schijfruimte/)).toBeInTheDocument()
  }

  it('biedt een kleinere versie aan en haalt die op en start die', async () => {
    await triggerRuimtegebrek()
    expect(screen.getByText(/Vrij: 3,0 GB; nodig: 10,0 GB/)).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: /Neem Film kleiner/ }))
    await waitFor(() => expect(window.location.hash).toBe('#/afspelen/release-kleiner'))
    expect(fetchMock).toHaveBeenCalledWith('/api/spots/spot-kleiner/nzb', expect.objectContaining({ method: 'POST' }))
    expect(fetchMock).toHaveBeenCalledWith('/api/download/release-kleiner', expect.objectContaining({ method: 'POST' }))
  })

  it('meldt wanneer er geen kleinere versie is', async () => {
    gekozenAlternatief = null
    await triggerRuimtegebrek()
    expect(screen.getByText('Er is geen kleinere versie die past. Maak ruimte vrij of kies een andere film.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Neem / })).not.toBeInTheDocument()
  })
})

describe('automatische MP4-omzetting', () => {
  let fetchMock: ReturnType<typeof vi.fn>
  let mp4Status = 200

  beforeEach(() => {
    mp4Status = 200
    fetchMock = vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      if (url.endsWith('/beschikbaarheid')) return { ok: false, status: 404, json: async () => ({}) }
      if (url.includes('/api/nzb/')) return { ok: true, status: 200, json: async () => ({ id: 'release-1', bestanden: [], video: null, wachtwoord: false }) }
      if (url.includes('/api/download/')) return { ok: false, status: 404, json: async () => ({}) }
      if (url.includes('/mp4')) return { ok: mp4Status < 300, status: mp4Status, json: async () => ({ melding: 'ffmpeg ontbreekt' }), body: { cancel: async () => {} } }
      return { ok: true, status: 206, json: async () => ({}), body: { cancel: async () => {} } }
    })
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => { cleanup(); vi.unstubAllGlobals() })

  async function zetOm() {
    render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="release-1" /></QueryClientProvider>)
    fireEvent.error(document.querySelector('video')!)
    await waitFor(() => expect(document.querySelector('video')).toHaveAttribute('src', '/api/stream/release-1/mp4?start=0'))
  }

  it('schakelt automatisch over naar de MP4-stream als de browser de originele video weigert', async () => {
    await zetOm()
    expect(screen.getByText('Omgezet voor de browser')).toBeInTheDocument()
  })

  it('verplaatst het startpunt met de zoekknoppen', async () => {
    await zetOm()
    fireEvent.click(screen.getByRole('button', { name: '+5 min' }))
    await waitFor(() => expect(document.querySelector('video')).toHaveAttribute('src', '/api/stream/release-1/mp4?start=300'))
  })

  it('meldt wanneer ffmpeg ontbreekt', async () => {
    mp4Status = 501
    await zetOm()
    fireEvent.error(document.querySelector('video')!)
    expect(await screen.findByRole('alert')).toHaveTextContent('ffmpeg ontbreekt op de server — gebruik Open in VLC.')
  })
})

describe('ondertitels in de speler', () => {
  const ondertitels = [
    { bestand: 'Subs/Film nl.srt', taal: 'nl', label: 'Nederlands' },
    { bestand: 'Film & extra.en.srt', taal: 'en', label: 'English' },
  ]
  const playerFetch = (lijst: unknown = ondertitels, status = 200) => vi.fn(async (input: RequestInfo | URL) => {
    const url = String(input)
    if (url.includes('/api/nzb/') && url.includes('/ondertitels')) return { ok: status < 400, status, json: async () => lijst }
    if (url.includes('/api/nzb/') && url.endsWith('/beschikbaarheid')) return { ok: false, status: 404, json: async () => ({}) }
    if (url.includes('/api/nzb/')) return { ok: true, status: 200, json: async () => ({ id: 'release-1', bestanden: [], video: null, wachtwoord: false }) }
    if (url.includes('/api/download/')) return { ok: false, status: 404, json: async () => ({}) }
    return { ok: false, status: 404, json: async () => ({}) }
  })
  const renderPlayer = (id = 'release/id') => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId={id} /></QueryClientProvider>)
  const tracks = (video: HTMLVideoElement) => {
    const modes = [{ mode: 'disabled' as TextTrackMode }, { mode: 'disabled' as TextTrackMode }]
    Object.defineProperty(video, 'textTracks', { configurable: true, value: modes })
    return modes
  }

  beforeEach(() => localStorage.removeItem('nzbstreamer.speler.ondertitels'))
  afterEach(() => { cleanup(); vi.unstubAllGlobals(); localStorage.removeItem('nzbstreamer.speler.ondertitels') })

  it('maakt tracks met gecodeerde bestandsnaam, taal en label', async () => {
    vi.stubGlobal('fetch', playerFetch())
    const { container } = renderPlayer()
    await screen.findByRole('combobox', { name: 'Ondertitels' })
    const track = container.querySelector('track')!
    expect(track.getAttribute('src')).toBe('/api/nzb/release%2Fid/ondertitel?bestand=Subs%2FFilm%20nl.srt')
    expect(track).toHaveAttribute('srclang', 'nl')
    expect(track).toHaveAttribute('label', 'Nederlands')
  })

  it('zet Nederlands standaard aan als de voorkeur aan staat', async () => {
    localStorage.setItem('nzbstreamer.speler.ondertitels', JSON.stringify({ aan: true, taal: 'nl' }))
    vi.stubGlobal('fetch', playerFetch())
    const { container } = renderPlayer()
    const modes = tracks(container.querySelector('video')!)
    await screen.findByRole('combobox', { name: 'Ondertitels' })
    await waitFor(() => expect(modes.map(track => track.mode)).toEqual(['showing', 'disabled']))
  })

  it('laat ondertitels uit wanneer de voorkeur uit staat en bewaart de handmatige keuze', async () => {
    localStorage.setItem('nzbstreamer.speler.ondertitels', JSON.stringify({ aan: false, taal: 'uit' }))
    vi.stubGlobal('fetch', playerFetch())
    const { container } = renderPlayer()
    const modes = tracks(container.querySelector('video')!)
    const keuze = await screen.findByRole('combobox', { name: 'Ondertitels' })
    await waitFor(() => expect(modes.map(track => track.mode)).toEqual(['disabled', 'disabled']))
    fireEvent.change(keuze, { target: { value: '1' } })
    expect(modes.map(track => track.mode)).toEqual(['disabled', 'showing'])
    expect(JSON.parse(localStorage.getItem('nzbstreamer.speler.ondertitels')!)).toEqual({ aan: true, taal: 'en' })
    fireEvent.change(keuze, { target: { value: 'uit' } })
    expect(modes.map(track => track.mode)).toEqual(['disabled', 'disabled'])
    expect(JSON.parse(localStorage.getItem('nzbstreamer.speler.ondertitels')!)).toEqual({ aan: false, taal: 'uit' })
  })

  it('bewaart Duits of onbekend niet als Engelse taalvoorkeur', async () => {
    const lijst = [...ondertitels, { bestand: 'Film.de.srt', taal: 'de', label: 'Deutsch' }, { bestand: 'Film.xx.srt', taal: 'xx', label: 'Onbekend' }]
    localStorage.setItem('nzbstreamer.speler.ondertitels', JSON.stringify({ aan: true, taal: 'nl' }))
    vi.stubGlobal('fetch', playerFetch(lijst))
    const { container } = renderPlayer()
    const video = container.querySelector('video')!
    Object.defineProperty(video, 'textTracks', { configurable: true, value: lijst.map(() => ({ mode: 'disabled' as TextTrackMode })) })
    const keuze = await screen.findByRole('combobox', { name: 'Ondertitels' })
    fireEvent.change(keuze, { target: { value: '2' } })
    expect(JSON.parse(localStorage.getItem('nzbstreamer.speler.ondertitels')!)).toEqual({ aan: true, taal: 'nl' })
    fireEvent.change(keuze, { target: { value: '3' } })
    expect(JSON.parse(localStorage.getItem('nzbstreamer.speler.ondertitels')!)).toEqual({ aan: true, taal: 'nl' })
  })

  it('verbergt het menu bij een lege ondertitellijst of een API-fout', async () => {
    vi.stubGlobal('fetch', playerFetch([]))
    renderPlayer()
    await waitFor(() => expect(screen.queryByRole('combobox', { name: 'Ondertitels' })).not.toBeInTheDocument())
    cleanup()
    vi.stubGlobal('fetch', playerFetch([], 503))
    renderPlayer()
    await waitFor(() => expect(screen.queryByRole('combobox', { name: 'Ondertitels' })).not.toBeInTheDocument())
    expect(document.querySelector('video')).toBeInTheDocument()
  })
})

describe('online ondertitels in de speler', () => {
  const resultaten = [
    { id: 'sub/first', taal: 'nl', naam: 'Film passend.srt', downloads: 1234, bron: 'Subdl', hashKlopt: true, slechthorend: true, score: 100 },
    { id: 'sub second', taal: 'en', naam: 'Film.srt', downloads: 12, bron: 'OpenSubtitles', hashKlopt: false, slechthorend: false, score: 50 },
  ]
  let fetchMock: ReturnType<typeof vi.fn>
  let zoekStatus = 200
  let pluginAanwezig = true

  beforeEach(() => { zoekStatus = 200; pluginAanwezig = true })
  afterEach(() => { cleanup(); vi.unstubAllGlobals() })

  function zetFetch() {
    fetchMock = vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      if (url === '/api/plugins') return { ok: true, status: 200, json: async () => pluginAanwezig ? [{ id: 'ondertitels', naam: 'Ondertitels', versie: '1' }] : [] }
      if (url.endsWith('/moviehash')) return { ok: true, status: 200, json: async () => ({ hash: 'abc123', grootte: 123 }) }
      if (url.includes('/api/plugin/ondertitels/zoek')) return { ok: zoekStatus < 400, status: zoekStatus, json: async () => zoekStatus < 400 ? resultaten : { detail: zoekStatus === 503 ? 'plugin down' : 'limiet' } }
      if (url.includes('/api/nzb/') && url.includes('/ondertitels')) return { ok: true, status: 200, json: async () => [] }
      if (url.endsWith('/beschikbaarheid')) return { ok: false, status: 404, json: async () => ({}) }
      if (url === '/api/nzb/release%2Fid') return { ok: true, status: 200, json: async () => ({ id: 'release/id', bestanden: [], video: 'Film.2020.1080p.WEB-DL.mkv', wachtwoord: false }) }
      if (url.includes('/api/download/')) return { ok: false, status: 404, json: async () => ({}) }
      return { ok: true, status: 206, json: async () => ({}), body: { cancel: async () => {} } }
    })
    vi.stubGlobal('fetch', fetchMock)
  }

  function renderPlayer(context: SpelerContext = { titel: 'Film & Co', jaar: 2020, tmdb: 42, imdb: 'tt0012345', seizoen: 2, aflevering: 3 }) {
    return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="release/id" context={context} /></QueryClientProvider>)
  }

  it('zoekt met film/seriegegevens, moviehash en URL-gecodeerde parameters; toont badges en zet de eerste aan', async () => {
    zetFetch()
    const { container } = renderPlayer()
    fireEvent.click(await screen.findByRole('button', { name: 'Online zoeken' }))
    const eerste = await screen.findByRole('button', { name: /Film passend/ })
    expect(eerste).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByText('past precies')).toBeInTheDocument()
    expect(screen.getByText('SDH')).toBeInTheDocument()
    await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => String(url).includes('/moviehash'))).toBe(true))
    const zoekUrl = new URL(String(fetchMock.mock.calls.find(([url]) => String(url).includes('/api/plugin/ondertitels/zoek'))?.[0]), 'http://localhost')
    expect(zoekUrl.searchParams.get('titel')).toBe('Film & Co')
    expect(zoekUrl.searchParams.get('jaar')).toBe('2020')
    expect(zoekUrl.searchParams.get('seizoen')).toBe('2')
    expect(zoekUrl.searchParams.get('aflevering')).toBe('3')
    expect(zoekUrl.searchParams.get('tmdb')).toBe('42')
    expect(zoekUrl.searchParams.get('imdb')).toBe('tt0012345')
    expect(zoekUrl.searchParams.get('release')).toBe('Film.2020.1080p.WEB-DL.mkv')
    expect(zoekUrl.searchParams.get('hash')).toBe('abc123')
    expect(container.querySelector('track')).toHaveAttribute('src', '/api/plugin/ondertitels/ondertitel/sub%2Ffirst')
    expect(container.querySelector('track')).toHaveAttribute('default')
    fireEvent.click(screen.getByRole('button', { name: /Film.srt/ }))
    expect(container.querySelector('track')).toHaveAttribute('src', '/api/plugin/ondertitels/ondertitel/sub%20second')
    expect(container.querySelector('track')).toHaveAttribute('default')
  })

  it('stuurt voor een film geen seizoen- of afleveringsnummer mee', async () => {
    zetFetch()
    renderPlayer({ titel: 'Film & Co', jaar: 2020, tmdb: 42, imdb: 'tt0012345' })
    fireEvent.click(await screen.findByRole('button', { name: 'Online zoeken' }))
    await screen.findByRole('button', { name: /Film passend/ })
    const zoekUrl = new URL(String(fetchMock.mock.calls.find(([url]) => String(url).includes('/api/plugin/ondertitels/zoek'))?.[0]), 'http://localhost')
    expect(zoekUrl.searchParams.get('titel')).toBe('Film & Co')
    expect(zoekUrl.searchParams.get('jaar')).toBe('2020')
    expect(zoekUrl.searchParams.has('seizoen')).toBe(false)
    expect(zoekUrl.searchParams.has('aflevering')).toBe(false)
  })

  it.each([[503, /Ondertitelplugin niet actief of API-sleutel ontbreekt/], [429, /Daglimiet bereikt/]])('toont juiste melding bij HTTP %i', async (status, melding) => {
    zoekStatus = status
    zetFetch()
    renderPlayer()
    fireEvent.click(await screen.findByRole('button', { name: 'Online zoeken' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(melding)
    if (status === 503) expect(screen.getByRole('link', { name: 'Naar plugins' })).toHaveAttribute('href', '#/plugins')
  })

  it('verbergt online zoeken wanneer de plugin ontbreekt', async () => {
    pluginAanwezig = false
    zetFetch()
    renderPlayer()
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Online zoeken' })).not.toBeInTheDocument())
  })
})

describe('speler-sneltoetsen', () => {
  beforeEach(() => {
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      if (url.endsWith('/beschikbaarheid')) return { ok: false, status: 404, json: async () => ({}) }
      if (url.includes('/api/nzb/') && url.includes('/ondertitels')) return { ok: true, status: 200, json: async () => [] }
      if (url.includes('/api/nzb/')) return { ok: true, status: 200, json: async () => ({ id: 'release-1', bestanden: [], video: null, wachtwoord: false }) }
      if (url.includes('/api/plugins')) return { ok: true, status: 200, json: async () => [] }
      if (url.includes('/api/download/')) return { ok: false, status: 404, json: async () => ({}) }
      return { ok: true, status: 206, json: async () => ({}), body: { cancel: async () => {} } }
    }))
  })
  afterEach(() => { cleanup(); vi.unstubAllGlobals() })

  it('zoekt, pauzeert, springt, past volume aan en dempt', async () => {
    const { container } = render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="release-1" /></QueryClientProvider>)
    await waitFor(() => expect(container.querySelector('video')).toBeInTheDocument())
    const video = container.querySelector('video')!
    Object.defineProperty(video, 'currentTime', { configurable: true, writable: true, value: 100 })
    Object.defineProperty(video, 'volume', { configurable: true, writable: true, value: .5 })
    Object.defineProperty(video, 'paused', { configurable: true, get: () => true })
    const play = vi.spyOn(video, 'play').mockResolvedValue()
    const pause = vi.spyOn(video, 'pause').mockImplementation(() => {})
    fireEvent.keyDown(window, { key: 'ArrowLeft' })
    expect(video.currentTime).toBe(90)
    fireEvent.keyDown(window, { key: 'l' })
    expect(video.currentTime).toBe(120)
    fireEvent.keyDown(window, { key: 'ArrowUp' })
    expect(video.volume).toBeCloseTo(.55)
    fireEvent.keyDown(window, { key: 'm' })
    expect(video.muted).toBe(true)
    fireEvent.keyDown(window, { key: 'k' })
    expect(play).toHaveBeenCalled()
    Object.defineProperty(video, 'paused', { configurable: true, get: () => false })
    fireEvent.keyDown(window, { key: ' ' })
    expect(pause).toHaveBeenCalled()
  })

  it('negeert sneltoetsen wanneer focus in een invoerveld staat', async () => {
    const { container } = render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Speler releaseId="release-1" /></QueryClientProvider>)
    await waitFor(() => expect(container.querySelector('video')).toBeInTheDocument())
    const video = container.querySelector('video')!
    Object.defineProperty(video, 'currentTime', { configurable: true, writable: true, value: 100 })
    const input = document.createElement('input')
    document.body.append(input)
    input.focus()
    fireEvent.keyDown(input, { key: 'ArrowLeft' })
    expect(video.currentTime).toBe(100)
    input.remove()
  })
})
