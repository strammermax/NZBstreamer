import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { Plugins } from './Plugins'
import { leesRoute } from '../../onderdelen/route'

afterEach(() => { cleanup(); vi.unstubAllGlobals() })

function toon() {
  return render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Plugins /></QueryClientProvider>)
}

function antwoord(ok: boolean, data: unknown, status = 200) {
  return { ok, status, statusText: ok ? 'OK' : 'Unavailable', json: async () => data }
}

const pluginManifest = { id: 'boeken', naam: 'Boeken', versie: '1.2.0', programma: 'boeken.exe' }
function mockPluginApi(overrides: Record<string, () => Response | Promise<Response>> = {}) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const key = `${init?.method ?? 'GET'} ${url}`
    if (overrides[key]) return overrides[key]()
    if (url === '/api/health') return Response.json({ status: 'ok', versie: '1.0' })
    if (url === '/api/plugins/status') return Response.json([{ id: 'boeken', ingeschakeld: true, draait: true, poort: 5050, herstarts: 0, fout: null }])
    if (url === '/api/plugins') return Response.json([pluginManifest])
    return new Response(null, { status: 204 })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

describe('Plugins-scherm', () => {
  it('toont pluginnaam, versie, omschrijving en gebeurtenislabels', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => url === '/api/health'
      ? antwoord(true, { status: 'ok', versie: '1.2.3' })
      : antwoord(true, [{ id: 'boeken', naam: 'Boeken', versie: '2.0', programma: 'boeken.exe', omschrijving: 'Leest boeken.', gebeurtenissen: ['nzb-geopend', 'afspelen'] }])))
    toon()
    expect(await screen.findByText('Boeken')).toBeInTheDocument()
    expect(screen.getByText('Versie 2.0')).toBeInTheDocument()
    expect(screen.getByText('Leest boeken.')).toBeInTheDocument()
    expect(screen.getByText('nzb-geopend')).toBeInTheDocument()
  })

  it('toont de lege toestand en serverversie', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => url === '/api/health'
      ? antwoord(true, { status: 'ok', versie: '1.2.3' }) : antwoord(true, [])))
    toon()
    expect(await screen.findByText('Nog geen plugins.', { exact: false })).toBeInTheDocument()
    expect(await screen.findByText('Server: versie 1.2.3')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'uitleg over plugins' })).toHaveAttribute('href', 'docs/plugins.md')
  })

  it('meldt wanneer de health-check niet bereikbaar is', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => url === '/api/health'
      ? antwoord(false, {}, 503) : antwoord(true, [])))
    toon()
    expect(await screen.findByText('Server niet bereikbaar')).toBeInTheDocument()
  })

  it('heeft de plugins-hashroute', () => {
    expect(leesRoute('#/plugins')).toEqual({ scherm: 'plugins' })
  })

  it('bouwt de vijf soorten velden uit het schema en bewaart alleen gewijzigde waarden', async () => {
    const schema = [
      { sleutel: 'url', soort: 'tekst', label: 'Serveradres', standaard: 'http://oud', uitleg: 'Bereikbaar vanaf de server.' },
      { sleutel: 'threads', soort: 'getal', label: 'Verbindingen', standaard: 4, min: 1, max: 12 },
      { sleutel: 'aan', soort: 'aan', label: 'Ingeschakeld', standaard: true },
      { sleutel: 'kwaliteit', soort: 'keuze', label: 'Kwaliteit', standaard: 'hoog', keuzes: ['laag', 'hoog'] },
      { sleutel: 'token', soort: 'geheim', label: 'API-token' },
    ]
    const manifest = { id: 'boeken', naam: 'Boeken', versie: '1.0', programma: 'boeken.exe', instellingen: schema }
    const put = vi.fn(async (_url: string, _init?: RequestInit) => antwoord(true, {}))
    const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
      if (url === '/api/health') return antwoord(true, { status: 'ok', versie: '1.0' })
      if (url === '/api/plugins') return antwoord(true, [manifest])
      if (url === '/api/plugins/status') return antwoord(true, [{ id: 'boeken', ingeschakeld: true, draait: true, poort: 5050, herstarts: 2, fout: null }])
      if (url.endsWith('/instellingen') && init?.method === 'PUT') { put(url, init); return antwoord(true, {}) }
      if (url.endsWith('/instellingen')) return antwoord(true, { waarden: { url: 'http://oud', threads: 4, aan: true, kwaliteit: 'hoog' }, geheimen: { token: true } })
      return antwoord(true, {})
    })
    vi.stubGlobal('fetch', fetchMock)
    toon()

    expect(await screen.findByText('Draait · herstart 2 keer')).toBeInTheDocument()
    const url = await screen.findByLabelText('Serveradres')
    expect(url).toHaveValue('http://oud')
    expect(screen.getByText('Bereikbaar vanaf de server.')).toBeInTheDocument()
    expect(screen.getByLabelText('Verbindingen')).toHaveAttribute('min', '1')
    expect(screen.getByLabelText('Verbindingen')).toHaveAttribute('max', '12')
    expect(screen.getByLabelText('Ingeschakeld')).toBeChecked()
    expect(screen.getByLabelText('Kwaliteit').querySelectorAll('option')).toHaveLength(2)
    expect(screen.getByText('Ingevuld')).toBeInTheDocument()
    const token = screen.getByLabelText('API-token')
    expect(token).toHaveValue('')
    expect(document.body).not.toHaveTextContent('supergeheim')

    fireEvent.change(token, { target: { value: 'supergeheim' } })
    fireEvent.change(token, { target: { value: '' } })
    expect(token).toHaveValue('')
    fireEvent.change(url, { target: { value: 'http://nieuw' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    await waitFor(() => expect(put).toHaveBeenCalledTimes(1))
    expect(JSON.parse(String(put.mock.calls[0]?.[1]?.body))).toEqual({ url: 'http://nieuw' })
    expect(localStorage.getItem('supergeheim')).toBeNull()
  })

  it('stuurt een geheim alleen bij invoer of expliciet wissen en toont veldfouten', async () => {
    const manifest = { id: 'boeken', naam: 'Boeken', versie: '1.0', programma: 'boeken.exe', instellingen: [{ sleutel: 'token', soort: 'geheim', label: 'API-token' }, { sleutel: 'naam', soort: 'tekst', label: 'Naam' }] }
    const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
      if (url === '/api/health') return antwoord(true, { status: 'ok', versie: '1.0' })
      if (url === '/api/plugins') return antwoord(true, [manifest])
      if (url === '/api/plugins/status') return antwoord(true, [{ id: 'boeken', ingeschakeld: true, draait: false, poort: null, herstarts: 1, fout: 'gestopt' }])
      if (url.endsWith('/instellingen') && init?.method === 'PUT') return antwoord(false, { fouten: { naam: 'Naam is verplicht.' } }, 400)
      if (url.endsWith('/instellingen')) return antwoord(true, { waarden: { naam: 'oud' }, geheimen: { token: true } })
      return antwoord(true, {})
    })
    vi.stubGlobal('fetch', fetchMock)
    toon()
    expect(await screen.findByText('Gestopt: gestopt')).toBeInTheDocument()
    await screen.findByLabelText('API-token')
    expect(fetchMock.mock.calls.some(([url, init]) => url.endsWith('/instellingen') && init?.method === 'PUT')).toBe(false)
    fireEvent.click(screen.getByRole('button', { name: 'Wissen' }))
    fireEvent.change(screen.getByLabelText('Naam'), { target: { value: '' } })
    fireEvent.click(screen.getByRole('button', { name: 'Opslaan' }))
    expect(await screen.findByText('Naam is verplicht.')).toBeInTheDocument()
    const put = fetchMock.mock.calls.find(([url, init]) => url.endsWith('/instellingen') && init?.method === 'PUT')
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ token: '', naam: '' })
  })

  it('installeert een zip met het juiste contenttype en toont de installatieversie', async () => {
    const fetchMock = mockPluginApi({ 'POST /api/plugins': () => Response.json({ plugin: pluginManifest, vorigeVersie: null }) })
    toon()
    const zip = new File(['zipdata'], 'boeken.zip', { type: 'application/zip' })
    fireEvent.change(screen.getByLabelText('Plugin-zipbestand kiezen'), { target: { files: [zip] } })
    expect(await screen.findByText('Boeken 1.2.0 geïnstalleerd.')).toBeInTheDocument()
    const call = fetchMock.mock.calls.find(([url, init]) => url === '/api/plugins' && init?.method === 'POST')
    expect(call?.[1]?.headers).toMatchObject({ 'Content-Type': 'application/zip' })
    expect(call?.[1]?.body).toBe(zip)
  })

  it('meldt bijwerken, terugzetten en fouten bij installatie', async () => {
    const upgrade = mockPluginApi({ 'POST /api/plugins': () => Response.json({ plugin: pluginManifest, vorigeVersie: '1.0.0' }) })
    toon()
    fireEvent.change(screen.getByLabelText('Plugin-zipbestand kiezen'), { target: { files: [new File(['x'], 'boeken.zip')] } })
    expect(await screen.findByText('Boeken bijgewerkt van 1.0.0 naar 1.2.0.')).toBeInTheDocument()
    expect(upgrade).toHaveBeenCalled()

    cleanup()
    const downgrade = mockPluginApi({ 'POST /api/plugins': () => Response.json({ plugin: { ...pluginManifest, versie: '0.9.0' }, vorigeVersie: '1.0.0' }) })
    toon()
    fireEvent.change(screen.getByLabelText('Plugin-zipbestand kiezen'), { target: { files: [new File(['x'], 'boeken.zip')] } })
    expect(await screen.findByText('Boeken teruggezet naar 0.9.0 (van 1.0.0).')).toBeInTheDocument()
    expect(downgrade).toHaveBeenCalled()

    cleanup()
    mockPluginApi({ 'POST /api/plugins': () => Response.json({ melding: 'Deze ZIP is ongeldig.' }, { status: 400 }) })
    toon()
    fireEvent.change(screen.getByLabelText('Plugin-zipbestand kiezen'), { target: { files: [new File(['x'], 'boeken.zip')] } })
    expect(await screen.findByRole('alert')).toHaveTextContent('Deze ZIP is ongeldig.')
  })

  it('vraagt bevestiging voor verwijderen en stuurt gegevens alleen met expliciet vinkje mee', async () => {
    const fetchMock = mockPluginApi({ 'DELETE /api/plugins/boeken': () => new Response(null, { status: 204 }) })
    toon()
    await screen.findByText('Boeken')
    fireEvent.click(screen.getByRole('button', { name: 'Verwijderen' }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Annuleren' }))
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === 'DELETE')).toBe(false)

    fireEvent.click(screen.getByRole('button', { name: 'Verwijderen' }))
    fireEvent.click(screen.getByRole('button', { name: 'Plugin verwijderen' }))
    await screen.findByText('Boeken verwijderd.')
    expect(fetchMock.mock.calls.some(([url, init]) => url === '/api/plugins/boeken' && init?.method === 'DELETE')).toBe(true)
    expect(fetchMock.mock.calls.some(([url]) => url.includes('?gegevens=true'))).toBe(false)
  })

  it('voegt bij verwijderen alleen na het vinkje de gegevensquery toe', async () => {
    const fetchMock = mockPluginApi({ 'DELETE /api/plugins/boeken?gegevens=true': () => new Response(null, { status: 204 }) })
    toon()
    await screen.findByText('Boeken')
    fireEvent.click(screen.getByRole('button', { name: 'Verwijderen' }))
    fireEvent.click(screen.getByLabelText('Ook instellingen en gegevens wissen'))
    fireEvent.click(screen.getByRole('button', { name: 'Plugin verwijderen' }))
    await screen.findByText('Boeken verwijderd.')
    expect(fetchMock.mock.calls.some(([url, init]) => url === '/api/plugins/boeken?gegevens=true' && init?.method === 'DELETE')).toBe(true)
  })

  it('bevestigt het exportwachtwoord en stuurt het wachtwoord nooit naar localStorage', async () => {
    const fetchMock = mockPluginApi({ 'POST /api/plugins/export': () => new Response(new Blob(['export']), { status: 200 }) })
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:test')
    const klik = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    toon()
    fireEvent.change(screen.getByLabelText('Wachtwoord (minimaal 8 tekens)'), { target: { value: 'geheim123' } })
    fireEvent.change(screen.getByLabelText('Herhaal wachtwoord'), { target: { value: 'anders123' } })
    expect(screen.getByRole('button', { name: 'Instellingen exporteren' })).toBeDisabled()
    fireEvent.change(screen.getByLabelText('Herhaal wachtwoord'), { target: { value: 'geheim123' } })
    fireEvent.click(screen.getByRole('button', { name: 'Instellingen exporteren' }))
    expect(await screen.findByText('Plugininstellingen geëxporteerd.')).toBeInTheDocument()
    const call = fetchMock.mock.calls.find(([url, init]) => url === '/api/plugins/export' && init?.method === 'POST')
    expect(JSON.parse(String(call?.[1]?.body))).toEqual({ wachtwoord: 'geheim123' })
    expect(localStorage.getItem('geheim123')).toBeNull()
    expect(klik).toHaveBeenCalled()
  })

  it('importeert met base64 en toont welke plugins zijn teruggezet', async () => {
    const fetchMock = mockPluginApi({ 'POST /api/plugins/import': () => Response.json(['boeken', 'ondertitels']) })
    toon()
    fireEvent.change(screen.getByLabelText('Exportbestand'), { target: { files: [new File(['zipbytes'], 'backup.nzbsp')] } })
    fireEvent.change(screen.getByLabelText('Wachtwoord', { selector: 'input' }), { target: { value: 'geheim123' } })
    fireEvent.click(screen.getByRole('button', { name: 'Importeren' }))
    expect(await screen.findByText('Teruggezet: boeken, ondertitels.')).toBeInTheDocument()
    const call = fetchMock.mock.calls.find(([url, init]) => url === '/api/plugins/import' && init?.method === 'POST')
    expect(JSON.parse(String(call?.[1]?.body))).toEqual({ wachtwoord: 'geheim123', bestand: 'emlwYnl0ZXM=' })
    expect(localStorage.getItem('geheim123')).toBeNull()
  })
})
