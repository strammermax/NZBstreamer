import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { ApiFout, api, haal } from '@/api/client'
import WensenPagina from './index'

const mocks = vi.hoisted(() => ({ haal: vi.fn(), metadataInstellingen: vi.fn() }))
vi.mock('@/api/client', async (importOriginal) => {
  const echt = await importOriginal<typeof import('@/api/client')>()
  return { ...echt, haal: mocks.haal, api: { ...echt.api, metadataInstellingen: mocks.metadataInstellingen } }
})

describe('Wensenlijstpagina', () => {
  it('legt uit wanneer de wensenlijstplugin niet actief is', async () => {
    vi.mocked(haal).mockRejectedValue(new ApiFout(503, 'Plugin niet actief'))
    vi.mocked(api.metadataInstellingen).mockResolvedValue({ aan: true, taal: 'nl-NL', sleutelIngesteld: false })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><MemoryRouter><WensenPagina /></MemoryRouter></QueryClientProvider>)
    expect(await screen.findByText(/De plugin Wensenlijst is niet geïnstalleerd/)).toBeVisible()
  })
})
