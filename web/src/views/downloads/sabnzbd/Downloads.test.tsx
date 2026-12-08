import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../../api/client'
import { Downloads } from './Downloads'

vi.mock('../../../api/client', () => ({ api: {
  sabnzbdWachtrij: vi.fn(), sabnzbdWachtrijActie: vi.fn(), sabnzbdWachtrijVerwijderen: vi.fn(),
} }))

describe('SABnzbd-downloads', () => {
  beforeEach(() => {
    vi.mocked(api.sabnzbdWachtrij).mockResolvedValue({ status: 'Idle', snelheid: '0 B/s', totaal: '1 GB', resterend: '0 min', items: [{ id: 'a1', naam: 'Dune.nzb', status: 'Downloading', procent: 35, grootte: '1 GB', resterend: '5 min', categorie: 'movies' }] })
    vi.mocked(api.sabnzbdWachtrijActie).mockResolvedValue(undefined)
    vi.mocked(api.sabnzbdWachtrijVerwijderen).mockResolvedValue(undefined)
  })

  it('toont voortgang en pauzeert de wachtrij', async () => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><Downloads /></QueryClientProvider>)
    expect(await screen.findByText('Dune.nzb')).toBeVisible()
    expect(screen.getByRole('progressbar', { name: 'Voortgang Dune.nzb' })).toHaveAttribute('value', '35')
    fireEvent.click(screen.getByRole('button', { name: 'Pauzeren' }))
    await waitFor(() => expect(vi.mocked(api.sabnzbdWachtrijActie).mock.calls[0]?.[0]).toBe('pause'))
  })
})
