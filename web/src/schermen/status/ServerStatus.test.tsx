import { cleanup, render, screen, fireEvent, waitFor, within } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ServerStatus, StatusOverzicht } from './ServerStatus'

function toon() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><ServerStatus /></QueryClientProvider>)
}

function toonOverzicht() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><StatusOverzicht /></QueryClientProvider>)
}

afterEach(() => { cleanup(); vi.unstubAllGlobals() })

describe('ServerStatus', () => {
  it('toont ok met versie', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => new Response(JSON.stringify(url === '/api/health' ? { status: 'ok', versie: '1.2.3' } : []))))
    toon()
    expect(await screen.findByText('Server: ok (v1.2.3)')).toBeInTheDocument()
  })

  it('toont fout als de server weg is', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => url === '/api/health' ? new Response('', { status: 503 }) : Response.json([])))
    toon()
    expect(await screen.findByText('Server: niet bereikbaar')).toBeInTheDocument()
  })

  it('toont de tien slechtste beschikbaarheidsuitslagen', async () => {
    const rijen = Array.from({ length: 12 }, (_, i) => ({ nzbId: `nzb-${i}`, getest: 100, ontbrekend: i, wanneer: '', compleet: false, percentage: 100 - i }))
    vi.stubGlobal('fetch', vi.fn(async (url: string) => new Response(JSON.stringify(url === '/api/health' ? { status: 'ok', versie: '1.2.3' } : rijen))))
    toon()
    expect(await screen.findByText('Usenet: 12 uitslagen')).toBeInTheDocument()
    expect(screen.getAllByRole('link')).toHaveLength(10)
    expect(screen.getByRole('link', { name: /91% · 9 ontbrekend/ })).toHaveAttribute('href', '#/nzb/nzb-9')
  })
})

describe('statusoverzicht', () => {
  const data = (url: string) => {
    if (url === '/api/health') return { status: 'ok', versie: '2.0' }
    if (url === '/api/spots/sync') return { bezig: false, laatste: 3, hoogste: 4, spots: 1250, nieuwLaatsteRonde: 8, laatsteRonde: '2026-12-06T12:00:00Z', fout: null }
    if (url === '/api/plugins/status') return [{ id: 'ondertitels', draait: true, poort: 1, herstarts: 2, fout: null }]
    if (url === '/api/instellingen/bibliotheek') return { map: 'D:/Media', basisUrl: 'http://server' }
    if (url === '/api/bibliotheek') return [{ nzbId: 'film-a', titel: 'Film A', pad: 'Film A.strm', toegevoegd: '', automatisch: true }, { nzbId: 'film-b', titel: 'Film B', pad: 'Film B.strm', toegevoegd: '', automatisch: false }]
    return [{ nzbId: 'film-a', getest: 10, ontbrekend: 0, wanneer: '2026-12-06T12:00:00Z', compleet: true, percentage: 100 }]
  }

  it('toont alle vijf kaarten met hun gegevens en synchroniseert op knopdruk', async () => {
    const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url === '/api/spots/sync' && init?.method === 'POST') return Response.json({ ...data(url), bezig: true }, { status: 202 })
      return Response.json(data(url))
    })
    vi.stubGlobal('fetch', fetchMock)
    toonOverzicht()
    expect(await screen.findByText('Versie 2.0')).toBeInTheDocument()
    expect(screen.getByText('1.250 spots')).toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'Plugins' })).toHaveTextContent('ondertitels: draait · 2 herstarts')
    expect(screen.getByText('2 items')).toBeInTheDocument()
    expect(screen.getByText('1 automatisch toegevoegd')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Compleet · 0 ontbrekend/ })).toHaveAttribute('href', '#/nzb/film-a')
    fireEvent.click(screen.getByRole('button', { name: 'Nu synchroniseren' }))
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith('/api/spots/sync', expect.objectContaining({ method: 'POST' })))
  })

  it('isoleert een pluginfout en toont de overige kaarten', async () => {
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => String(input) === '/api/plugins/status'
      ? Response.json({ detail: 'plugins offline' }, { status: 503 })
      : Response.json(data(String(input)))))
    toonOverzicht()
    const pluginKaart = await screen.findByRole('region', { name: 'Plugins' })
    expect(await within(pluginKaart).findByRole('alert')).toHaveTextContent('Gegevens konden niet worden geladen.')
    expect(await screen.findByText('1.250 spots')).toBeInTheDocument()
    expect(screen.getByText('2 items')).toBeInTheDocument()
  })

  it('toont de instellingenlink als de bibliotheek niet is ingesteld of API 409 geeft', async () => {
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      if (url === '/api/instellingen/bibliotheek') return Response.json({ map: 'D:/Media', basisUrl: 'http://server' })
      if (url === '/api/bibliotheek') return Response.json({ detail: 'niet ingesteld' }, { status: 409 })
      return Response.json(data(url))
    }))
    toonOverzicht()
    const kaart = await screen.findByRole('region', { name: 'Bibliotheek' })
    expect(await within(kaart).findByText('Niet ingesteld.')).toBeInTheDocument()
    expect(within(kaart).getByRole('link', { name: 'Bibliotheek instellen' })).toHaveAttribute('href', '#/instellingen')
  })
})
