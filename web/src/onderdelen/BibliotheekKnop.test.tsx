import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api, ApiFout } from '../api/client'
import { BibliotheekKnop } from './BibliotheekKnop'

const item = { nzbId: 'nzb-a', titel: 'Film', pad: 'Films/Film/Film.strm', toegevoegd: '2026-12-06T10:00:00Z' }
const toon = (ui: React.ReactNode) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{ui}</QueryClientProvider>)
afterEach(() => { cleanup(); vi.restoreAllMocks() })

describe('knop bibliotheek', () => {
  it('haalt de NZB van een spot op en linkt bij 409 naar de juiste instelling', async () => {
    vi.spyOn(api, 'bibliotheek').mockResolvedValue([])
    vi.spyOn(api, 'spotNzb').mockResolvedValue({ id: item.nzbId, bestanden: [], video: null, wachtwoord: false })
    vi.spyOn(api, 'bibliotheekToevoegen').mockRejectedValue(new ApiFout(409, 'Stel map en serveradres in.'))
    toon(<BibliotheekKnop spotId="spot-a" />)
    fireEvent.click(await screen.findByRole('button', { name: 'In bibliotheek' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Stel map en serveradres in.')
    expect(screen.getByRole('link', { name: 'Naar Instellingen → Bibliotheek' })).toHaveAttribute('href', '#/instellingen?tab=bibliotheek')
    expect(api.spotNzb).toHaveBeenCalledWith('spot-a')
    expect(api.bibliotheekToevoegen).toHaveBeenCalledWith('nzb-a')
  })

  it('toont de bevestiging en verwijdert een item', async () => {
    let items = [] as typeof item[]
    vi.spyOn(api, 'bibliotheek').mockImplementation(async () => items)
    vi.spyOn(api, 'bibliotheekToevoegen').mockImplementation(async () => { items = [item]; return item })
    const verwijderen = vi.spyOn(api, 'bibliotheekVerwijderen').mockImplementation(async () => { items = [] })
    toon(<BibliotheekKnop nzbId="nzb-a" />)
    fireEvent.click(await screen.findByRole('button', { name: 'In bibliotheek' }))
    expect(await screen.findByRole('button', { name: 'In bibliotheek ✓' })).toBeDisabled()
    fireEvent.click(screen.getByRole('button', { name: 'Verwijderen' }))
    await waitFor(() => expect(verwijderen).toHaveBeenCalledWith('nzb-a'))
    await waitFor(() => expect(screen.getByRole('button', { name: 'In bibliotheek' })).toBeEnabled())
  })
})
