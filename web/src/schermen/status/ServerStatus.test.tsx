import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ServerStatus } from './ServerStatus'

function toon() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><ServerStatus /></QueryClientProvider>)
}

afterEach(() => vi.unstubAllGlobals())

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
