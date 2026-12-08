import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { Posters } from './Posters'

vi.mock('../../api/client', () => ({ api: {
  spots: vi.fn(), spotsSyncStatus: vi.fn(), spotsSyncStart: vi.fn(), spotsInfo: vi.fn(), spotAfbeeldingUrl: vi.fn(() => '/poster'),
} }))
vi.mock('../../api/metadataSessie', () => ({ metadataBeschikbaar: () => false, metadataNietBeschikbaar: vi.fn() }))
vi.mock('../../onderdelen/route', () => ({ ga: vi.fn() }))
vi.mock('../../onderdelen/BewaardeSter', () => ({ BewaardeSter: () => null }))

describe('Spot zoeken', () => {
  afterEach(() => { window.location.hash = '' })

  it('stuurt de zoekterm door en toont het zoekresultaat', async () => {
    vi.mocked(api.spots).mockResolvedValue({ totaal: 1, spots: [{
      messageId: 'film@test', titel: 'Dune (2021)', tag: '', poster: 'tester', categorie: 0, subCats: ['z0'], grootte: 1000,
      datum: '2026-12-08T10:00:00Z', spotterId: null,
    }] })
    vi.mocked(api.spotsSyncStatus).mockResolvedValue({ bezig: false, laatste: 0, hoogste: 0, spots: 1, nieuwLaatsteRonde: 0, laatsteRonde: null, fout: null })
    vi.mocked(api.spotsSyncStart).mockResolvedValue({ bezig: false, laatste: 0, hoogste: 0, spots: 1, nieuwLaatsteRonde: 0, laatsteRonde: null, fout: null })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><Posters /></QueryClientProvider>)
    const input = screen.getByRole('searchbox', { name: 'Zoekterm' })
    fireEvent.change(input, { target: { value: 'Dune' } })
    await waitFor(() => expect(api.spots).toHaveBeenLastCalledWith(expect.objectContaining({ q: 'Dune' })), { timeout: 2000 })
    expect(await screen.findByRole('button', { name: 'Open Dune (2021)' })).toBeVisible()
  })
})
