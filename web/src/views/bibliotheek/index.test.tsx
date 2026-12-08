import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { haal, api } from '@/api/client'
import BibliotheekPlugins from './index'

const mocks = vi.hoisted(() => ({ haal: vi.fn(), plugins: vi.fn() }))
vi.mock('@/api/client', async (importOriginal) => {
  const echt = await importOriginal<typeof import('@/api/client')>()
  return { ...echt, haal: mocks.haal, api: { ...echt.api, plugins: mocks.plugins } }
})

describe('Streamerbibliotheek', () => {
  beforeEach(() => { vi.clearAllMocks() })
  it('laadt en toont de items van de gekozen plugin', async () => {
    vi.mocked(api.plugins).mockResolvedValue([{ id: 'jellystreamer', naam: 'JellyStreamer', versie: '1', programma: 'jellystreamer' }])
    vi.mocked(haal).mockResolvedValue([{ nzbId: 'abc', titel: 'Film', pad: 'Films/Film.strm', toegevoegd: '2026-12-01T10:00:00Z', automatisch: true }])
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><BibliotheekPlugins /></QueryClientProvider>)
    expect(await screen.findByText('Film')).toBeVisible()
    expect(haal).toHaveBeenCalledWith('/api/plugin/jellystreamer/items')
  })
})
