import { render, screen, fireEvent, cleanup } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it } from 'vitest'
import { Posters } from './Posters'
import { Detail } from '../detail/Detail'
import { Speler } from '../speler/Speler'
import { leesRoute } from '../../onderdelen/route'
afterEach(cleanup)

const toon = (ui: React.ReactNode) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{ui}</QueryClientProvider>)

describe('posters → detail → speler', () => {
  it('toont postkaarten en filtert op categorie', async () => {
    toon(<Posters />)
    expect((await screen.findAllByRole('button', { name: 'Sterrenstof' })).length).toBeGreaterThan(0)
    fireEvent.click((await screen.findAllByRole('button', { name: /Boeken/ }))[0])
    expect((await screen.findAllByRole('button', { name: 'Kookboek Zomer' })).length).toBeGreaterThan(0)
    expect(screen.queryAllByRole('button', { name: 'Sterrenstof' })).toHaveLength(0)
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
