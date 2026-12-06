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
      if (url === '/api/plugins/status') return antwoord(true, [{ id: 'boeken', draait: true, poort: 5050, herstarts: 2, fout: null }])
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
      if (url === '/api/plugins/status') return antwoord(true, [{ id: 'boeken', draait: false, poort: null, herstarts: 1, fout: 'gestopt' }])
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
})
