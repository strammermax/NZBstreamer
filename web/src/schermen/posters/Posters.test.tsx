import { render, screen, fireEvent } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'
import { Posters } from './Posters'
import { Detail } from '../detail/Detail'
import { Speler } from '../speler/Speler'
import { leesRoute } from '../../onderdelen/route'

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
    expect(screen.getAllByRole('button', { name: /Afspelen/ })).toHaveLength(2)
  })

  it('speler toont eerst het wachtscherm', async () => {
    toon(<Speler releaseId="f6-a" />)
    expect(await screen.findByRole('status')).toHaveTextContent('Wordt voorbereid')
  })

  it('routes worden goed gelezen', () => {
    expect(leesRoute('#/film/f3')).toEqual({ scherm: 'detail', id: 'f3' })
    expect(leesRoute('#/afspelen/f3-a')).toEqual({ scherm: 'speler', releaseId: 'f3-a' })
    expect(leesRoute('')).toEqual({ scherm: 'posters' })
  })
})
