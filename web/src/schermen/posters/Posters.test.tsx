import { render, screen, fireEvent, cleanup, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { Posters } from './Posters'
import { Detail } from '../detail/Detail'
import { Speler } from '../speler/Speler'
import { leesRoute } from '../../onderdelen/route'
afterEach(cleanup)
beforeEach(() => {
  vi.restoreAllMocks()
  vi.spyOn(api, 'spotsSyncStatus').mockResolvedValue({ bezig: false, laatste: 1, hoogste: 1, spots: 1, nieuwLaatsteRonde: 0, laatsteRonde: null, fout: null })
})

const spot = (messageId: string, titel: string) => ({ messageId, titel, tag: '1080p', poster: 'Afzender', categorie: 0, subCats: ['z0'], grootte: 1_000_000_000, datum: new Date().toISOString(), spotterId: null })

const toon = (ui: React.ReactNode) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{ui}</QueryClientProvider>)

describe('posters → detail → speler', () => {
  it('toont spots uit de API', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 1, spots: [spot('msg-1', 'Echte film')] })
    toon(<Posters />)
    expect(await screen.findAllByRole('button', { name: 'Echte film' })).toHaveLength(2)
    expect(screen.getByText('Afzender')).toBeInTheDocument()
  })

  it('stuurt de zoekterm na debounce naar de spots-API', async () => {
    const spots = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Alles/ }))
    fireEvent.change(screen.getByLabelText('Zoekterm'), { target: { value: 'spid' } })
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ q: 'spid' })), { timeout: 1000 })
  })

  it('stuurt de Spotnet-categorie en subcategorie mee', async () => {
    const spots = vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Series/ }))
    await waitFor(() => expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ categorie: 0, sub: 'z1' })))
  })

  it('laadt de volgende pagina bij Meer laden', async () => {
    const spots = vi.spyOn(api, 'spots').mockImplementation(async vraag => ({ totaal: 51, spots: vraag?.pagina === 1 ? [spot('1', 'Eerste')] : [spot('51', 'Volgende')] }))
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Alles/ }))
    expect(await screen.findAllByRole('button', { name: 'Eerste' })).toHaveLength(2)
    fireEvent.click(screen.getByRole('button', { name: 'Meer laden' }))
    expect(await screen.findAllByRole('button', { name: 'Volgende' })).toHaveLength(2)
    expect(spots).toHaveBeenLastCalledWith(expect.objectContaining({ pagina: 2 }))
  })

  it('toont uitleg wanneer de spotdatabase leeg is', async () => {
    vi.spyOn(api, 'spots').mockResolvedValue({ totaal: 0, spots: [] })
    toon(<Posters />)
    fireEvent.click(screen.getByRole('button', { name: /Alles/ }))
    expect(await screen.findByText(/Nog geen spots — eerste keer ophalen duurt enkele minuten/)).toBeInTheDocument()
  })

  it('detail toont releases met afspeelknop', async () => {
    toon(<Detail id="f6" />)
    expect(await screen.findByText(/Sterrenstof/, { selector: 'h2' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Afspelen/ })).toBeInTheDocument()
    expect(screen.getAllByRole('tab')).toHaveLength(3)
  })

  it('speler toont de echte stream direct met laadstatus', async () => {
    toon(<Speler releaseId="f6-a" />)
    expect(await screen.findByRole('status')).toHaveTextContent('Laden')
    expect(screen.getByRole('button', { name: /Open in VLC/ })).toBeInTheDocument()
  })

  it('routes worden goed gelezen', () => {
    expect(leesRoute('#/film/f3')).toEqual({ scherm: 'detail', id: 'f3' })
    expect(leesRoute('#/afspelen/f3-a')).toEqual({ scherm: 'speler', releaseId: 'f3-a' })
    expect(leesRoute('')).toEqual({ scherm: 'posters' })
  })
})

describe('detail', () => {
  it('toont wachtwoord, versies en bestanden', async () => {
    toon(<Detail id="f3" />)                        // nr 3: heeft een wachtwoord
    expect(await screen.findByText('nep3Ww')).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /GB|MB/ }).length).toBeGreaterThanOrEqual(2)
    fireEvent.click(screen.getByRole('tab', { name: /Bestanden/ }))
    expect(screen.getByText(/part01\.rar/)).toBeInTheDocument()
  })
})

describe('detail extra', () => {
  it('reactie plaatsen en citeren', async () => {
    toon(<Detail id="f2" />)                        // nr 2: twee reacties
    const citeer = await screen.findAllByRole('button', { name: /Citeer/ })
    fireEvent.click(citeer[0])
    expect((screen.getByLabelText('Reactie') as HTMLTextAreaElement).value).toMatch(/schreef:\n> /)
    fireEvent.click(screen.getByRole('button', { name: 'Plaatsen' }))
    expect(await screen.findByText(/Reacties \(3\)/)).toBeInTheDocument()
  })
  it('lange reactie wordt ingekort met uitklapknop', async () => {
    toon(<Detail id="f3" />)
    expect(await screen.findByRole('button', { name: /Toon volledige reactie/ })).toBeInTheDocument()
  })
  it('watchlist-ster wisselt', async () => {
    toon(<Detail id="f1" />)
    const ster = await screen.findByRole('button', { name: '☆' })
    fireEvent.click(ster)
    expect(screen.getByRole('button', { name: '⭐' })).toHaveAttribute('aria-pressed', 'true')
  })
})
