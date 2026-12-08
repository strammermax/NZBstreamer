import { fireEvent, render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { api, haal } from '@/api/client'
import { STANDAARD_WEERGAVE } from '@/views/spots/filterState/weergaveInstellingen'
import SpotKaart from './SpotKaart'
import type { Spot } from './types'

vi.mock('@/api/client', () => ({ api: { spotNzb: vi.fn() }, haal: vi.fn() }))

const spot = { messageId: 'a@test', titel: 'Proeffilm 1080p', poster: 'x', spotterId: 'S1', datum: '2026-01-01T00:00:00Z', grootte: 1000, categorie: 0, subCats: ['z0'] } as unknown as Spot
const Speler = () => <p>speler {useLocation().pathname}</p>

const toon = (velden = STANDAARD_WEERGAVE.kaartvelden, verborgen: string[] = []) => {
  vi.mocked(haal).mockResolvedValue([{ plugin: 'emby', id: 'voeg', label: 'Emby', icoon: null, bij: 'spot', categorieen: null, rol: '' }])
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <Routes>
          <Route path="/" element={<SpotKaart spot={spot} info={null} bewaard={false} favorieteSpotter={false} sab={false} wisselBewaard={() => {}} wisselSpotter={() => {}} velden={velden} verborgenKnoppen={verborgen} />} />
          <Route path="/afspelen/:id" element={<Speler />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('Spotkaart', () => {
  it('opent de webspeler met de knop Speel', async () => {
    vi.mocked(api.spotNzb).mockResolvedValue({ id: 'nzb1' } as Awaited<ReturnType<typeof api.spotNzb>>)
    toon()
    fireEvent.click(screen.getByRole('button', { name: /Speel/ }))
    expect(await screen.findByText('speler /afspelen/nzb1')).toBeInTheDocument()
    expect(api.spotNzb).toHaveBeenCalledWith('a@test')
  })

  it('toont de knop van een plugin', async () => {
    toon()
    expect(await screen.findByRole('button', { name: 'Emby' })).toBeInTheDocument()
  })

  it('kan een spotter als favoriet markeren', () => {
    const wisselSpotter = vi.fn()
    vi.mocked(haal).mockResolvedValue([])
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><MemoryRouter><SpotKaart spot={spot} info={null} bewaard={false} favorieteSpotter={false} sab={false} wisselBewaard={() => {}} wisselSpotter={wisselSpotter} velden={STANDAARD_WEERGAVE.kaartvelden} /></MemoryRouter></QueryClientProvider>)
    fireEvent.click(screen.getByRole('button', { name: 'Spotter als favoriet markeren: x' }))
    expect(wisselSpotter).toHaveBeenCalledWith('S1')
  })

  it('verbergt uitgezette knoppen', async () => {
    toon({ ...STANDAARD_WEERGAVE.kaartvelden, speel: false }, ['emby/voeg'])
    await vi.waitFor(() => expect(haal).toHaveBeenCalled())
    await new Promise((klaar) => setTimeout(klaar, 20))
    expect(screen.queryByRole('button', { name: /Speel|Emby/ })).not.toBeInTheDocument()
  })
})
