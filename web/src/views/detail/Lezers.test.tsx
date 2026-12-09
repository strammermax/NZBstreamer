import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { MemoryRouter } from 'react-router'
import type { NzbInfo } from '@/api/typen'
import Boeken from './Boeken'
import Muziek from './Muziek'
import MuziekProvider from '@/onderdelen/muziek/MuziekProvider'
import { haal } from '@/api/client'

vi.mock('@/api/client', async (importOriginal) => ({ ...(await importOriginal<typeof import('@/api/client')>()), haal: vi.fn() }))

const nzb: NzbInfo = { id: 'release-1', bestanden: [{ naam: 'Dune.pdf', grootte: 100, segmenten: 1, ontbrekend: 0 }], video: null, wachtwoord: false }
const renderMetQuery = (element: ReactNode) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{element}</QueryClientProvider>)

describe('boek- en muziekreleases', () => {
  afterEach(() => vi.restoreAllMocks())
  beforeEach(() => vi.mocked(haal).mockResolvedValue({ nummers: [], hoes: null, downloadNodig: false, fase: null, procent: null }))

  it('meldt wanneer er geen boekbestanden in de release zitten', () => {
    renderMetQuery(<Boeken nzb={{ ...nzb, bestanden: [{ naam: 'readme.nfo', grootte: 10, segmenten: 1, ontbrekend: 0 }] }} hoes="/poster" laden={false} mislukt={false} />)
    expect(screen.getByText('Geen losse boeken gevonden. Download de release met DDL.')).toBeVisible()
  })

  it('meldt wanneer er geen afspeelbare audiobestanden zijn', () => {
    renderMetQuery(<Muziek nzb={{ ...nzb, bestanden: [{ naam: 'cover.jpg', grootte: 10, segmenten: 1, ontbrekend: 0 }] }} hoes="/poster" laden={false} mislukt={false} />)
    expect(screen.getByText('Geen afspeelbare muziekbestanden gevonden. Download de release met DDL.')).toBeVisible()
  })

  it('start het hele album en schakelt door naar het volgende nummer', async () => {
    vi.mocked(haal).mockResolvedValue({ nummers: [
      { nr: 1, schijf: '1', bestand: '01.mp3', titel: 'Eerste', artiest: 'Voorbeeldartiest', album: 'Testalbum', jaar: 2024, duurSec: 120, bytes: 100, afspeelbaar: true, url: '/stream/01' },
      { nr: 2, schijf: '1', bestand: '02.mp3', titel: 'Tweede', artiest: null, duurSec: 130, bytes: 100, afspeelbaar: true, url: '/stream/02' },
    ], hoes: null, downloadNodig: false, fase: null, procent: null })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<MemoryRouter><QueryClientProvider client={client}><MuziekProvider><Muziek nzb={nzb} hoes="/poster" laden={false} mislukt={false} /></MuziekProvider></QueryClientProvider></MemoryRouter>)
    fireEvent.click(await screen.findByRole('button', { name: '▶ Alles afspelen' }))
    await waitFor(() => expect(document.querySelector('audio')).toHaveAttribute('src', '/stream/01'))
    expect(screen.getAllByText('Eerste')).toHaveLength(2)
    expect(screen.getByText(/Voorbeeldartiest · Testalbum · 2024 · 1 · 2:00/)).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Volgend nummer' }))
    expect(document.querySelector('audio')).toHaveAttribute('src', '/stream/02')
    expect(screen.getAllByText('Tweede')).toHaveLength(2)
  })

  it('speelt een eigen muziekvoorbeeldfragment maximaal 30 seconden af', async () => {
    vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {})
    vi.mocked(haal).mockResolvedValue({ nummers: [
      { nr: 1, schijf: null, bestand: '01.mp3', titel: 'Eerste', artiest: null, album: null, jaar: null, duurSec: 120, bytes: 100, afspeelbaar: true, url: '/stream/01' },
    ], hoes: null, downloadNodig: false, fase: null, procent: null })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<MemoryRouter><QueryClientProvider client={client}><MuziekProvider><Muziek nzb={nzb} hoes="/poster" laden={false} mislukt={false} /></MuziekProvider></QueryClientProvider></MemoryRouter>)
    fireEvent.click(await screen.findByRole('button', { name: 'Voorbeeldfragment Eerste' }))
    const audio = document.querySelector('audio')!
    expect(audio).toHaveAttribute('src', '/stream/01')
    Object.defineProperty(audio, 'currentTime', { configurable: true, value: 30 })
    fireEvent.timeUpdate(audio)
    await waitFor(() => expect(document.querySelector('audio')).toBeNull())
  })
})
