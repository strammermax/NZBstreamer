import { cleanup, render, screen } from '@testing-library/react'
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
})
