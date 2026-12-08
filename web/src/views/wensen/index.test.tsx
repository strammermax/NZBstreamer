import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiFout, api, haal } from '@/api/client'
import WensenPagina from './index'

const mocks = vi.hoisted(() => ({ haal: vi.fn(), metadataInstellingen: vi.fn() }))
vi.mock('@/api/client', async (importOriginal) => {
  const echt = await importOriginal<typeof import('@/api/client')>()
  return { ...echt, haal: mocks.haal, api: { ...echt.api, metadataInstellingen: mocks.metadataInstellingen } }
})

describe('Wensenlijstpagina', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('legt uit wanneer de wensenlijstplugin niet actief is', async () => {
    vi.mocked(haal).mockRejectedValue(new ApiFout(503, 'Plugin niet actief'))
    vi.mocked(api.metadataInstellingen).mockResolvedValue({ aan: true, taal: 'nl-NL', sleutelIngesteld: false })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><MemoryRouter><WensenPagina /></MemoryRouter></QueryClientProvider>)
    expect(await screen.findByText(/De plugin Wensenlijst is niet geïnstalleerd/)).toBeVisible()
  })

  it('zoekt een titel en zet de treffer op de wensenlijst', async () => {
    vi.mocked(api.metadataInstellingen).mockResolvedValue({ aan: true, taal: 'nl-NL', sleutelIngesteld: true })
    vi.mocked(haal).mockImplementation(async <T,>(pad: string, init?: RequestInit) => {
      if (pad.endsWith('/wensen') && !init) return [] as T
      if (pad.endsWith('/automatisch')) return { aan: false, minimumResolutie: null } as T
      if (pad.includes('/zoeken?')) return { treffers: [{ tmdbId: 101, soort: 'film', titel: 'Dune', jaar: 2021, poster: null, omschrijving: 'Sciencefiction', releaseDatum: null, wensId: null, spot: null }] } as T
      if (pad.endsWith('/wensen') && init?.method === 'POST') return { id: 1 } as T
      throw new Error(`Onverwachte wensenlijstaanvraag: ${pad}`)
    })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><MemoryRouter><WensenPagina /></MemoryRouter></QueryClientProvider>)
    fireEvent.change(screen.getByRole('searchbox', { name: 'Titel' }), { target: { value: 'Dune' } })
    fireEvent.click(screen.getByRole('button', { name: 'Zoeken' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Op wensenlijst' }))
    await waitFor(() => expect(haal).toHaveBeenCalledWith('/api/plugin/wensenlijst/wensen', expect.objectContaining({ method: 'POST', body: expect.stringContaining('Dune') })))
  })
})
