import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api } from '@/api/client'
import HaalNieuweSpots from './HaalNieuweSpots'

describe('HaalNieuweSpots', () => {
  afterEach(() => vi.restoreAllMocks())

  it('start de sync en ververst daarna spotgegevens', async () => {
    vi.spyOn(api, 'spotsSyncStart').mockResolvedValue({} as Awaited<ReturnType<typeof api.spotsSyncStart>>)
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const invalideer = vi.spyOn(queryClient, 'invalidateQueries')
    render(<QueryClientProvider client={queryClient}><HaalNieuweSpots /></QueryClientProvider>)

    fireEvent.click(screen.getByRole('button', { name: 'Verversen & Nieuwe spots ophalen' }))

    await waitFor(() => expect(api.spotsSyncStart).toHaveBeenCalledOnce())
    await waitFor(() => expect(invalideer).toHaveBeenCalledWith({ queryKey: ['spots'] }))
    expect(invalideer).toHaveBeenCalledWith({ queryKey: ['browser-meldingen-spots'] })
  })
})
