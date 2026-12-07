import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { Instellingen } from './Instellingen'
import { leesRoute } from '../../onderdelen/route'

const pad = '/api/instellingen/verbindingen'
const achtergrondPad = '/api/instellingen/achtergrond'
const achtergrondWaarden = { periodeDagen: 90, afbeeldingen: true, beschrijvingen: false, reacties: true, syncMinuten: 20 }
const releasePad = '/api/instellingen/release'
const releaseWaarden = { maxResolutie: 1080 as const, codec: 'H.265' as const, maxGrootteGb: 12 }
const wachtwoordLijst = [{ wachtwoord: 'Secret & key', afzender: 'Poster X', categorie: 0, keren: 4, laatst: '2026-12-01T10:00:00Z', eigen: false }]
const wachtwoordInstellingen = { aan: true, maxKandidaten: 10 }
const opgeslagen = {
  host: 'news.example.org', poort: 563, ssl: true, gebruiker: 'gebruiker',
  wachtwoordIngesteld: true, maxVerbindingen: 12, syncVerbindingen: 3,
  streamVerbindingen: 9, retentieJaren: null,
}

async function toon(antwoord = new Response(null, { status: 204 })) {
  const fetchMock = vi.fn(async (_url: string, init?: RequestInit) =>
    init?.method ? antwoord.clone() : Response.json(opgeslagen))
  vi.stubGlobal('fetch', fetchMock)
  const client = new QueryClient()
  render(<QueryClientProvider client={client}><Instellingen /></QueryClientProvider>)
  await screen.findByDisplayValue(opgeslagen.host)
  return fetchMock
}

describe('instellingennavigatie', () => {
  it('toont alleen beschikbare tabs en verwijdert Komt later-items', async () => {
    await toon()
    expect(screen.getAllByRole('tab').map(tab => tab.textContent)).toContain('Verbindingen')
    expect(screen.queryByText('Komt later')).not.toBeInTheDocument()
    expect(screen.getByLabelText('Instelling')).toBeInTheDocument()
  })
})

async function toonAchtergrond(antwoord = Response.json(achtergrondWaarden)) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === achtergrondPad) return init?.method === 'PUT' ? antwoord.clone() : Response.json(achtergrondWaarden)
    return Response.json(opgeslagen)
  })
  vi.stubGlobal('fetch', fetchMock)
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><Instellingen /></QueryClientProvider>)
  await screen.findByDisplayValue(opgeslagen.host)
  fireEvent.click(screen.getByRole('tab', { name: 'Achtergrond' }))
  await screen.findByLabelText('Periode')
  return fetchMock
}

async function toonGeblokkeerd(blacklistUrl = '') {
  let verwijderd = false
  const blokkade = { spotterId: 'key/with space', poster: 'SpamPoster', reden: 'spam', sinds: '2026-12-01T10:00:00Z' }
  let blacklist = { url: blacklistUrl, aantal: 0, bijgewerkt: null as string | null }
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/instellingen/blacklist') {
      if (init?.method === 'PUT') { blacklist = { ...blacklist, ...JSON.parse(String(init.body)) }; return Response.json(blacklist) }
      return Response.json(blacklist)
    }
    if (url === '/api/instellingen/blacklist/bijwerken') return Response.json({ ...blacklist, aantal: 3, bijgewerkt: '2026-12-07T10:00:00Z' })
    if (url.startsWith('/api/spots/geblokkeerd/') && init?.method === 'DELETE') { verwijderd = true; return new Response(null, { status: 204 }) }
    if (url === '/api/spots/geblokkeerd') return Response.json(verwijderd ? [] : [blokkade])
    return Response.json(opgeslagen)
  })
  vi.stubGlobal('fetch', fetchMock)
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
  await screen.findByDisplayValue(opgeslagen.host)
  fireEvent.click(screen.getByRole('tab', { name: 'Geblokkeerd' }))
  await screen.findByText('SpamPoster')
  return fetchMock
}

async function toonRelease(antwoord = new Response(null, { status: 204 })) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === releasePad) return init?.method === 'PUT' ? antwoord.clone() : Response.json(releaseWaarden)
    return Response.json(opgeslagen)
  })
  vi.stubGlobal('fetch', fetchMock)
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
  await screen.findByDisplayValue(opgeslagen.host)
  fireEvent.click(screen.getByRole('tab', { name: 'Releasekeuze' }))
  await screen.findByLabelText('Codec')
  return fetchMock
}

async function toonMetadata(waarden = { aan: false, taal: 'nl-NL', sleutelIngesteld: false }) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/instellingen/metadata') return init?.method === 'PUT' ? new Response(null, { status: 204 }) : Response.json(waarden)
    if (url === '/api/instellingen/metadata/test') return Response.json({ melding: 'TMDB werkt.' })
    return Response.json(opgeslagen)
  })
  vi.stubGlobal('fetch', fetchMock)
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
  await screen.findByDisplayValue(opgeslagen.host)
  fireEvent.click(screen.getByRole('tab', { name: 'Posters (TMDB)' }))
  await screen.findByLabelText('TMDB API-sleutel')
  return fetchMock
}

async function toonControle(antwoord = new Response(null, { status: 204 })) {
  const waarden = { aan: true, uur: 3, dagen: 7 }
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/instellingen/controle') return init?.method === 'PUT' ? antwoord.clone() : Response.json(waarden)
    return Response.json(opgeslagen)
  })
  vi.stubGlobal('fetch', fetchMock)
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
  await screen.findByDisplayValue(opgeslagen.host)
  fireEvent.click(screen.getByRole('tab', { name: 'Usenet-controle' }))
  await screen.findByLabelText('Uur (0–23)')
  return fetchMock
}

async function toonBibliotheek(antwoord = new Response(null, { status: 204 })) {
  const waarden = { map: 'D:/Media', basisUrl: 'http://server:8100', automatisch: false, terugkijkDagen: 14, maxPerRonde: 10 }
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/instellingen/bibliotheek') return init?.method === 'PUT' ? antwoord.clone() : Response.json(waarden)
    return Response.json(opgeslagen)
  })
  vi.stubGlobal('fetch', fetchMock)
  window.location.hash = '#/instellingen?tab=bibliotheek'
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
  await screen.findByLabelText('Map op de server')
  return fetchMock
}

async function toonWachtwoorden(antwoord = new Response(null, { status: 204 })) {
  let rijen = [...wachtwoordLijst]
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/wachtwoorden') {
      if (init?.method === 'POST') { rijen = [...rijen, { ...wachtwoordLijst[0], wachtwoord: JSON.parse(String(init.body)).wachtwoord, eigen: true }]; return new Response(null, { status: 204 }) }
      if (init?.method === 'DELETE') { rijen = []; return new Response(null, { status: 204 }) }
      return Response.json(rijen)
    }
    if (url === '/api/instellingen/wachtwoorden') return init?.method === 'PUT' ? antwoord.clone() : Response.json(wachtwoordInstellingen)
    return Response.json(opgeslagen)
  })
  vi.stubGlobal('fetch', fetchMock)
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
  await screen.findByDisplayValue(opgeslagen.host)
  fireEvent.click(screen.getByRole('tab', { name: 'Wachtwoorden' }))
  await screen.findByLabelText('Eigen wachtwoord toevoegen')
  return fetchMock
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  window.location.hash = ''
  localStorage.removeItem('nzbstreamer.weergave')
  localStorage.removeItem('nzbstreamer.speler.ondertitels')
})

describe('Instellingen voor verbindingen', () => {
  it('laadt opgeslagen gegevens en toont alleen de wachtwoordstatus', async () => {
    const fetchMock = await toon()
    expect(leesRoute('#/instellingen')).toEqual({ scherm: 'instellingen' })
    expect(fetchMock).toHaveBeenCalledWith(pad, expect.anything())
    expect(screen.getByLabelText('Poort')).toHaveValue(563)
    expect(screen.getByLabelText('Gebruikersnaam')).toHaveValue('gebruiker')
    expect(screen.getByLabelText('SSL')).toBeChecked()
    expect(screen.getByText('•••••• (ingesteld)')).toBeInTheDocument()
    expect(document.querySelector('input[type="password"]')).toBeNull()
    expect(screen.queryByRole('tab', { name: /synchroniseren/i })).not.toBeInTheDocument()
  })

  it('slaat op met wachtwoord null en laadt het formulier opnieuw', async () => {
    const fetchMock = await toon()
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Opgeslagen')).toBeInTheDocument()
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(3))
    expect(fetchMock).toHaveBeenNthCalledWith(2, pad, expect.objectContaining({ method: 'PUT' }))
    expect(JSON.parse(String(fetchMock.mock.calls[1][1]?.body))).toEqual({
      host: 'news.example.org', poort: 563, ssl: true, gebruiker: 'gebruiker',
      wachtwoord: null, maxVerbindingen: 12, syncVerbindingen: 3, retentieJaren: null, bijnaam: 'Anoniem',
    })
  })

  it('stuurt een lege string bij expliciet wissen', async () => {
    const fetchMock = await toon()
    fireEvent.click(screen.getByRole('button', { name: 'Wissen' }))
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    expect(JSON.parse(String(fetchMock.mock.calls[1][1]?.body)).wachtwoord).toBe('')
  })

  it('koppelt een validatiefout aan het juiste veld', async () => {
    await toon(Response.json({ fouten: { host: 'Vul een host in.' } }, { status: 400 }))
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Vul een host in.')).toBeInTheDocument()
    expect(screen.getByLabelText('Host')).toHaveAccessibleDescription('Vul een host in.')
    expect(screen.getByLabelText('Poort')).not.toHaveAttribute('aria-invalid')
  })

  it.each([
    { ok: true, code: null, melding: 'Verbonden', verwacht: 'Verbonden (42 ms)' },
    { ok: false, code: 481, melding: 'Inloggen mislukt', verwacht: 'Inloggen mislukt (code 481)' },
  ])('test met de actuele formulierwaarden en toont $verwacht', async ({ verwacht, ...resultaat }) => {
    const fetchMock = await toon(Response.json({ ...resultaat, ms: 42 }))
    fireEvent.change(screen.getByLabelText('Host'), { target: { value: 'test.example.org' } })
    fireEvent.click(screen.getByRole('button', { name: 'Wijzigen' }))
    fireEvent.change(screen.getByLabelText('Wachtwoord'), { target: { value: 'nieuw' } })
    fireEvent.click(screen.getByRole('button', { name: 'Test verbinding' }))
    expect(screen.getByRole('button', { name: 'Verbinding testen…' })).toBeDisabled()
    expect(await screen.findByText(verwacht)).toBeInTheDocument()
    expect(fetchMock).toHaveBeenNthCalledWith(2, `${pad}/test`, expect.objectContaining({ method: 'POST' }))
    expect(JSON.parse(String(fetchMock.mock.calls[1][1]?.body))).toMatchObject({
      host: 'test.example.org', wachtwoord: 'nieuw',
    })
  })

  it('werkt de streamruimte live bij en waarschuwt bij SSL uit', async () => {
    await toon()
    expect(screen.getByText('Streamen/downloaden: 9 verbindingen')).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Maximum verbindingen'), { target: { value: '8' } })
    fireEvent.change(screen.getByLabelText('Verbindingen voor synchroniseren'), { target: { value: '2' } })
    expect(screen.getByText('Streamen/downloaden: 6 verbindingen')).toBeInTheDocument()
    fireEvent.click(screen.getByLabelText('SSL'))
    expect(screen.getByText('Alleen voor tests op deze computer')).toBeInTheDocument()
  })
})

describe('instelling voor spelerweergave', () => {
  it('bewaart de gekozen weergave voor de speler', async () => {
    localStorage.removeItem('nzbstreamer.speler.weergave')
    await toon()
    fireEvent.click(screen.getByRole('tab', { name: 'Speler' }))
    const keuze = await screen.findByLabelText('Weergave')
    expect(keuze).toHaveValue('pagina')
    fireEvent.change(keuze, { target: { value: 'popup' } })
    expect(localStorage.getItem('nzbstreamer.speler.weergave')).toBe('popup')
  })
})

describe('TMDB-posterinstellingen', () => {
  it('stuurt geen lege sleutel mee en bewaart de sleutel niet in de browser', async () => {
    localStorage.clear()
    const fetchMock = await toonMetadata()
    fireEvent.click(screen.getByRole('checkbox', { name: 'Posters en filminfo ophalen' }))
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ aan: true, taal: 'nl-NL' })
    expect(localStorage.getItem('tmdb')).toBeNull()
  })

  it('stuurt een ingevulde sleutel alleen met de opslaan-aanvraag mee', async () => {
    const fetchMock = await toonMetadata()
    const sleutel = screen.getByLabelText('TMDB API-sleutel')
    fireEvent.change(sleutel, { target: { value: 'geheime-tmdb-sleutel' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ aan: false, taal: 'nl-NL', sleutel: 'geheime-tmdb-sleutel' })
    expect(localStorage.getItem('geheime-tmdb-sleutel')).toBeNull()
  })

  it('stuurt een lege sleutel om de opgeslagen sleutel te wissen en kan de verbinding testen', async () => {
    const fetchMock = await toonMetadata({ aan: true, taal: 'nl-NL', sleutelIngesteld: true })
    fireEvent.click(screen.getByRole('button', { name: 'Testen' }))
    expect(await screen.findByText('TMDB werkt.')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledWith('/api/instellingen/metadata/test', expect.objectContaining({ method: 'POST' }))
    fireEvent.click(screen.getByRole('button', { name: 'Sleutel wissen' }))
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ aan: true, taal: 'nl-NL', sleutel: '' })
  })
})

describe('Usenet-controle-instellingen', () => {
  it('valideert uren en slaat de instellingen op', async () => {
    const fetchMock = await toonControle()
    fireEvent.change(screen.getByLabelText('Uur (0–23)'), { target: { value: '24' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Kies een uur van 0 tot 23.')).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalledWith('/api/instellingen/controle', expect.objectContaining({ method: 'PUT' }))
    fireEvent.change(screen.getByLabelText('Uur (0–23)'), { target: { value: '4' } })
    fireEvent.change(screen.getByLabelText('Elke hoeveel dagen (1–365)'), { target: { value: '14' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    const put = fetchMock.mock.calls.find(([url, init]) => url === '/api/instellingen/controle' && init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ aan: true, uur: 4, dagen: 14 })
  })

  it('toont server-validatiefouten bij het juiste veld', async () => {
    await toonControle(Response.json({ fouten: { dagen: 'Kies minimaal 1 dag.' } }, { status: 400 }))
    fireEvent.change(screen.getByLabelText('Elke hoeveel dagen (1–365)'), { target: { value: '8' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Kies minimaal 1 dag.')).toBeInTheDocument()
    expect(screen.getByLabelText('Elke hoeveel dagen (1–365)')).toHaveAttribute('aria-invalid', 'true')
  })
})

describe('Bibliotheekinstellingen', () => {
  it('laadt via de directe instellingenlink en slaat alle bibliotheekinstellingen op', async () => {
    const fetchMock = await toonBibliotheek()
    expect(screen.getByRole('tab', { name: 'Bibliotheek' })).toHaveAttribute('aria-selected', 'true')
    fireEvent.change(screen.getByLabelText('Map op de server'), { target: { value: 'D:/Films' } })
    fireEvent.change(screen.getByLabelText('Serveradres'), { target: { value: 'http://192.168.1.10:8100' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    const put = fetchMock.mock.calls.find(([url, init]) => url === '/api/instellingen/bibliotheek' && init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ map: 'D:/Films', basisUrl: 'http://192.168.1.10:8100', automatisch: false, terugkijkDagen: 14, maxPerRonde: 10 })
  })

  it('toont de automatische velden alleen bij inschakelen en bewaart de volledige configuratie', async () => {
    const fetchMock = await toonBibliotheek()
    expect(screen.queryByLabelText('Terugkijkperiode (dagen)')).not.toBeInTheDocument()
    fireEvent.click(screen.getByLabelText('Automatisch toevoegen'))
    expect(screen.getByLabelText('Terugkijkperiode (dagen)')).toHaveValue(14)
    expect(screen.getByLabelText('Maximaal per ronde')).toHaveValue(10)
    expect(screen.getByText(/Na elke spot-ophaalronde/)).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Terugkijkperiode (dagen)'), { target: { value: '30' } })
    fireEvent.change(screen.getByLabelText('Maximaal per ronde'), { target: { value: '20' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    const put = fetchMock.mock.calls.find(([url, init]) => url === '/api/instellingen/bibliotheek' && init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ map: 'D:/Media', basisUrl: 'http://server:8100', automatisch: true, terugkijkDagen: 30, maxPerRonde: 20 })
  })

  it('toont server-validatiefouten op de juiste velden', async () => {
    await toonBibliotheek(Response.json({ fouten: { map: 'Map is ongeldig.', basisUrl: 'Gebruik een bereikbaar adres.' } }, { status: 400 }))
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Map is ongeldig.')).toBeInTheDocument()
    expect(screen.getByText('Gebruik een bereikbaar adres.')).toBeInTheDocument()
    expect(screen.getByLabelText('Map op de server')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('Serveradres')).toHaveAttribute('aria-invalid', 'true')
  })

  it('toont een serverfout voor automatisch toevoegen bij de schakelaar', async () => {
    await toonBibliotheek(Response.json({ fouten: { automatisch: 'Vul eerst map en serveradres in.' } }, { status: 400 }))
    fireEvent.click(screen.getByLabelText('Automatisch toevoegen'))
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Vul eerst map en serveradres in.')).toBeInTheDocument()
    expect(screen.getByLabelText('Automatisch toevoegen')).toHaveAttribute('aria-invalid', 'true')
  })
})

describe('Weergave-instellingen', () => {
  it('bewaart filters en presentatie direct en herstelt de standaardwaarden', async () => {
    await toon()
    fireEvent.click(screen.getByRole('tab', { name: 'Weergave' }))
    fireEvent.click(screen.getByLabelText('Beeld'))
    fireEvent.click(screen.getByLabelText('Erotiek'))
    fireEvent.change(screen.getByLabelText('Standaardweergave'), { target: { value: 'lijst' } })
    fireEvent.change(screen.getByLabelText('Aantal per pagina'), { target: { value: '100' } })
    fireEvent.click(screen.getByLabelText('Versies groeperen'))
    fireEvent.click(screen.getByLabelText('IMDb-cijfer'))
    const opgeslagen = JSON.parse(localStorage.getItem('nzbstreamer.weergave') ?? '{}')
    expect(opgeslagen.versie).toBe(1)
    expect(opgeslagen.hoofdcategorieen.beeld).toBe(false)
    expect(opgeslagen.subcategorieen.erotiek).toBe(false)
    expect(opgeslagen.indeling).toBe('lijst')
    expect(opgeslagen.perPagina).toBe(100)
    expect(opgeslagen.gegroepeerd).toBe(false)
    expect(opgeslagen.kaartvelden.imdb).toBe(false)

    fireEvent.click(screen.getByRole('button', { name: 'Standaard herstellen' }))
    const hersteld = JSON.parse(localStorage.getItem('nzbstreamer.weergave') ?? '{}')
    expect(hersteld.hoofdcategorieen.beeld).toBe(true)
    expect(hersteld.subcategorieen.erotiek).toBe(true)
    expect(hersteld.indeling).toBe('kaarten')
    expect(hersteld.perPagina).toBe(50)
    expect(hersteld.gegroepeerd).toBe(true)
    expect(hersteld.kaartvelden.imdb).toBe(true)
  })
})

describe('Ondertitelvoorkeur', () => {
  it('bewaart de standaardtaal en de instelling voor standaard ondertitels lokaal', async () => {
    await toon()
    fireEvent.click(screen.getByRole('tab', { name: 'Speler' }))
    expect(screen.getByLabelText('Ondertitels standaard aan')).toBeChecked()
    fireEvent.change(screen.getByLabelText('Standaardtaal ondertitels'), { target: { value: 'en' } })
    expect(JSON.parse(localStorage.getItem('nzbstreamer.speler.ondertitels')!)).toEqual({ aan: true, taal: 'en' })
    fireEvent.click(screen.getByLabelText('Ondertitels standaard aan'))
    expect(JSON.parse(localStorage.getItem('nzbstreamer.speler.ondertitels')!)).toEqual({ aan: false, taal: 'uit' })
  })
})

describe('Snelheidstest', () => {
  afterEach(() => { localStorage.removeItem('nzbstreamer.recentNzb') })

  it('toont metingen, snelste rij en advies; Gebruik vult het maximum zonder op te slaan', async () => {
    localStorage.setItem('nzbstreamer.recentNzb', JSON.stringify([{ id: 'nzb-a', naam: 'film.nzb' }]))
    const metingen = [
      { verbindingen: 1, mBps: 9.6, segmenten: 90, fout: null },
      { verbindingen: 2, mBps: 10, segmenten: 110, fout: null },
      { verbindingen: 4, mBps: 5, segmenten: 50, fout: null },
      { verbindingen: 8, mBps: 0, segmenten: 0, fout: 'Geen segmenten beschikbaar' },
    ]
    const fetchMock = vi.fn(async (url: string, _init?: RequestInit) => url.endsWith('/snelheidstest/nzb-a')
      ? Response.json(metingen) : Response.json(opgeslagen))
    vi.stubGlobal('fetch', fetchMock)
    render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
    await screen.findByDisplayValue(opgeslagen.host)
    fireEvent.click(screen.getByRole('button', { name: 'Meten' }))

    expect(await screen.findByText('10.00')).toBeInTheDocument()
    expect(screen.getByText('Advies: 1 verbinding')).toBeInTheDocument()
    expect(screen.getByText('Snelste').closest('tr')).toHaveClass(/snelste/)
    expect(screen.getByText('Geen segmenten beschikbaar')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Gebruik 4' }))
    expect(screen.getByLabelText('Maximum verbindingen')).toHaveValue(4)
    expect(fetchMock).toHaveBeenCalledWith('/api/instellingen/verbindingen/snelheidstest/nzb-a', expect.objectContaining({ method: 'POST' }))
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === 'PUT')).toBe(false)
  })

  it('toont de servermelding bij een onbeschikbare newsserver', async () => {
    localStorage.setItem('nzbstreamer.recentNzb', JSON.stringify([{ id: 'nzb-a', naam: 'film.nzb' }]))
    const fetchMock = vi.fn(async (url: string) => url.endsWith('/snelheidstest/nzb-a')
      ? Response.json({ melding: 'Stel eerst een newsserver in.' }, { status: 503 }) : Response.json(opgeslagen))
    vi.stubGlobal('fetch', fetchMock)
    render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
    await screen.findByDisplayValue(opgeslagen.host)
    fireEvent.click(screen.getByRole('button', { name: 'Meten' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Stel eerst een newsserver in.')
  })
})

describe('Achtergrondinstellingen', () => {
  it('laadt periode, vooraf laden en synchronisatie-interval', async () => {
    const fetchMock = await toonAchtergrond()
    expect(fetchMock).toHaveBeenCalledWith(achtergrondPad, expect.anything())
    expect(screen.getByLabelText('Periode')).toHaveValue('90')
    expect(screen.getByLabelText('Afbeeldingen')).toBeChecked()
    expect(screen.getByLabelText('Beschrijvingen')).not.toBeChecked()
    expect(screen.getByLabelText('Reacties')).toBeChecked()
    expect(screen.getByLabelText('Synchroniseren elke (minuten)')).toHaveValue(20)
    expect(screen.getByRole('button', { name: 'Opslaan' })).toBeDisabled()
  })

  it('stuurt Alles als null en slaat vinkje en interval mee op', async () => {
    const fetchMock = await toonAchtergrond()
    fireEvent.change(screen.getByLabelText('Periode'), { target: { value: 'alles' } })
    fireEvent.click(screen.getByLabelText('Afbeeldingen'))
    fireEvent.change(screen.getByLabelText('Synchroniseren elke (minuten)'), { target: { value: '45' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByRole('status')).toHaveTextContent('Opgeslagen')
    const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(call?.[0]).toBe(achtergrondPad)
    expect(JSON.parse(String(call?.[1]?.body))).toEqual({ periodeDagen: null, afbeeldingen: false, beschrijvingen: false, reacties: true, syncMinuten: 45 })
  })

  it('toont de melding bij een 400-validatiefout', async () => {
    await toonAchtergrond(Response.json({ melding: 'Periode buiten bereik' }, { status: 400 }))
    fireEvent.change(screen.getByLabelText('Synchroniseren elke (minuten)'), { target: { value: '60' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Periode buiten bereik')
  })
})

describe('Geblokkeerde spotters', () => {
  it('toont de lege blacklist, slaat het adres op en vraagt bijwerken aan', async () => {
    const fetchMock = await toonGeblokkeerd()
    await screen.findByLabelText('Adres van de centrale blacklist')
    expect(screen.getByLabelText('Adres van de centrale blacklist')).toHaveValue('')
    expect(screen.getByText(/0 afzenders, nog niet bijgewerkt/)).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Adres van de centrale blacklist'), { target: { value: 'https://example.org/blacklist' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Adres opgeslagen.')).toBeInTheDocument()
    const put = fetchMock.mock.calls.find(([url, init]) => url === '/api/instellingen/blacklist' && init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ url: 'https://example.org/blacklist' })
    fireEvent.click(screen.getByRole('button', { name: 'Nu bijwerken' }))
    expect(await screen.findByText(/3 afzenders/)).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledWith('/api/instellingen/blacklist/bijwerken', expect.objectContaining({ method: 'POST' }))
  })

  it('toont serverfouten voor het adres en bijwerken', async () => {
    const fetchMock = await toonGeblokkeerd('https://example.org/list')
    await screen.findByLabelText('Adres van de centrale blacklist')
    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      if (url === '/api/instellingen/blacklist' && init?.method === 'PUT') return Response.json({ fouten: { url: 'Gebruik een geldig https-adres.' } }, { status: 400 })
      if (url === '/api/instellingen/blacklist/bijwerken') return Response.json({ melding: 'Bron tijdelijk onbereikbaar.' }, { status: 502 })
      if (url === '/api/instellingen/blacklist') return Response.json({ url: 'https://example.org/list', aantal: 0, bijgewerkt: null })
      if (url === '/api/spots/geblokkeerd') return Response.json([])
      return Response.json(opgeslagen)
    })
    fireEvent.change(screen.getByLabelText('Adres van de centrale blacklist'), { target: { value: 'fout adres' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Gebruik een geldig https-adres.')).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Adres van de centrale blacklist'), { target: { value: 'https://example.org/list' } })
    fireEvent.click(screen.getByRole('button', { name: 'Nu bijwerken' }))
    expect(await screen.findByText('Bron tijdelijk onbereikbaar.')).toBeInTheDocument()
  })

  it('toont blokkades en heft ze op met een ge-encode spotter-id', async () => {
    const fetchMock = await toonGeblokkeerd()
    expect(screen.getByText('key/with space')).toBeInTheDocument()
    expect(screen.getByText('spam')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Opheffen' }))
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith('/api/spots/geblokkeerd/key%2Fwith%20space', expect.objectContaining({ method: 'DELETE' })))
    expect(await screen.findByText('Je hebt niemand geblokkeerd.')).toBeInTheDocument()
  })
})

describe('Instellingen meenemen', () => {
  async function toonMeenemen() {
    const fetchMock = vi.fn(async (url: string) => {
      if (url === '/api/instellingen/export') return new Response(new Blob(['exportbestand']))
      if (url === '/api/instellingen/import') return new Response(null, { status: 204 })
      return Response.json(opgeslagen)
    })
    vi.stubGlobal('fetch', fetchMock)
    render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Instellingen /></QueryClientProvider>)
    await screen.findByDisplayValue(opgeslagen.host)
    fireEvent.click(screen.getByRole('tab', { name: 'Meenemen' }))
    await screen.findByLabelText('Wachtwoord (minimaal 8 tekens)')
    return fetchMock
  }

  it('exporteert alleen met herhaald wachtwoord van minimaal acht tekens', async () => {
    const fetchMock = await toonMeenemen()
    fireEvent.change(screen.getByLabelText('Wachtwoord (minimaal 8 tekens)'), { target: { value: 'geheim123' } })
    fireEvent.change(screen.getByLabelText('Herhaal wachtwoord'), { target: { value: 'anders123' } })
    expect(screen.getByRole('button', { name: 'Instellingen exporteren' })).toBeDisabled()
    fireEvent.change(screen.getByLabelText('Herhaal wachtwoord'), { target: { value: 'geheim123' } })
    fireEvent.click(screen.getByRole('button', { name: 'Instellingen exporteren' }))
    expect(await screen.findByRole('status')).toHaveTextContent('Instellingen geëxporteerd.')
    expect(fetchMock).toHaveBeenCalledWith('/api/instellingen/export', expect.objectContaining({ method: 'POST', body: JSON.stringify({ wachtwoord: 'geheim123' }) }))
    expect(screen.getByLabelText('Wachtwoord (minimaal 8 tekens)')).toHaveValue('')
  })

  it('vraagt bevestiging, stuurt bestand als base64 en toont importfouten', async () => {
    const fetchMock = await toonMeenemen()
    const bevestig = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true)
    const file = new File(['bestand-data'], 'instellingen.nzbs', { type: 'application/octet-stream' })
    fireEvent.change(screen.getByLabelText('Exportbestand'), { target: { files: [file] } })
    fireEvent.change(screen.getByLabelText('Wachtwoord', { selector: 'input' }), { target: { value: 'importgeheim' } })
    fireEvent.click(screen.getByRole('button', { name: 'Instellingen importeren' }))
    await waitFor(() => expect(bevestig).toHaveBeenCalledTimes(1))
    expect(fetchMock).not.toHaveBeenCalledWith('/api/instellingen/import', expect.anything())
    fireEvent.click(screen.getByRole('button', { name: 'Instellingen importeren' }))
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith('/api/instellingen/import', expect.objectContaining({ method: 'POST', body: JSON.stringify({ wachtwoord: 'importgeheim', bestand: 'YmVzdGFuZC1kYXRh' }) })))
    expect(await screen.findByRole('status')).toHaveTextContent('Instellingen geïmporteerd')
    bevestig.mockRestore()
  })

  it('toont een API-foutmelding en bewaart wachtwoorden niet in localStorage', async () => {
    const fetchMock = await toonMeenemen()
    fetchMock.mockImplementation(async (url: string) => {
      if (url === '/api/instellingen/export') return Response.json({ melding: 'Wachtwoord onjuist.' }, { status: 400 })
      return Response.json(opgeslagen)
    })
    const opgeslagenWaarden = window.localStorage.length
    fireEvent.change(screen.getByLabelText('Wachtwoord (minimaal 8 tekens)'), { target: { value: 'geheim123' } })
    fireEvent.change(screen.getByLabelText('Herhaal wachtwoord'), { target: { value: 'geheim123' } })
    fireEvent.click(screen.getByRole('button', { name: 'Instellingen exporteren' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Wachtwoord onjuist.')
    expect(window.localStorage.length).toBe(opgeslagenWaarden)
  })
})

describe('Releasekeuze', () => {
  it('slaat Geen voorkeur op als codec null', async () => {
    const fetchMock = await toonRelease()
    expect(screen.getByLabelText('Maximale resolutie')).toHaveValue('1080')
    fireEvent.change(screen.getByLabelText('Codec'), { target: { value: 'geen' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByRole('status')).toHaveTextContent('Opgeslagen')
    const put = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(put?.[0]).toBe(releasePad)
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ maxResolutie: 1080, codec: null, maxGrootteGb: 12 })
  })

  it('toont 400-fouten bij het bijbehorende veld', async () => {
    await toonRelease(Response.json({ fouten: { maxResolutie: 'Kies een lagere resolutie.' } }, { status: 400 }))
    fireEvent.change(screen.getByLabelText('Codec'), { target: { value: 'AV1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Kies een lagere resolutie.')).toBeInTheDocument()
    expect(screen.getByLabelText('Maximale resolutie')).toHaveAttribute('aria-invalid', 'true')
  })
})

describe('Wachtwoordtabel', () => {
  it('verbergt wachtwoorden standaard en toont ze met het oogje', async () => {
    await toonWachtwoorden()
    expect(screen.getByText('••••••')).toBeInTheDocument()
    expect(screen.queryByText('Secret & key')).toBeNull()
    expect(screen.getByText('Poster X')).toBeInTheDocument()
    expect(screen.getByText('4')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Wachtwoord tonen' }))
    expect(screen.getByText('Secret & key')).toBeInTheDocument()
  })

  it('stuurt een eigen wachtwoord via POST en verwijdert met ge-encode parameters', async () => {
    const fetchMock = await toonWachtwoorden()
    fireEvent.change(screen.getByLabelText('Eigen wachtwoord toevoegen'), { target: { value: 'mijn wachtwoord' } })
    fireEvent.click(screen.getByRole('button', { name: 'Toevoegen' }))
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith('/api/wachtwoorden', expect.objectContaining({ method: 'POST', body: JSON.stringify({ wachtwoord: 'mijn wachtwoord' }) })))
    fireEvent.click(screen.getAllByRole('button', { name: 'Verwijderen' })[0])
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith('/api/wachtwoorden?wachtwoord=Secret+%26+key&afzender=Poster+X', expect.objectContaining({ method: 'DELETE' })))
  })

  it('slaat de instellingen op en toont 400-veldmeldingen', async () => {
    const fetchMock = await toonWachtwoorden()
    fireEvent.click(screen.getByLabelText('Wachtwoorden onthouden en automatisch proberen'))
    fireEvent.change(screen.getByLabelText('Maximaal proberen'), { target: { value: '12' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await screen.findByText('Opgeslagen')
    let put = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(put?.[0]).toBe('/api/instellingen/wachtwoorden')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ aan: false, maxKandidaten: 12 })

    cleanup()
    await toonWachtwoorden(Response.json({ fouten: { maxKandidaten: 'Kies een getal van 1 tot 50.' } }, { status: 400 }))
    fireEvent.change(screen.getByLabelText('Maximaal proberen'), { target: { value: '11' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Kies een getal van 1 tot 50.')).toBeInTheDocument()
  })
})
