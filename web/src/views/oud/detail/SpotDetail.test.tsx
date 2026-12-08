import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import { api } from '../../../api/client'
import { SpotDetail } from './SpotDetail'

vi.mock('../../../api/client', () => ({ api: { spot: vi.fn() } }))

describe('Spotdetail', () => {
  it('toont een foutmelding als de spot niet geladen kan worden', async () => {
    vi.mocked(api.spot).mockRejectedValue(new Error('Spot niet gevonden'))
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><SpotDetail id="missing@test" /></QueryClientProvider>)
    expect(await screen.findByRole('alert')).toHaveTextContent('Spot niet gevonden')
  })
})
