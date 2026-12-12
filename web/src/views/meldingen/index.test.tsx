import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import MeldingenPagina from './index'

const meldingHooks = vi.hoisted(() => ({ useMeldingen: vi.fn(), useMeldingActies: vi.fn() }))
vi.mock('@/onderdelen/meldingen', () => ({
  ERNST: { info: 'info' }, SOORTEN: { treffer: 'Treffer' },
  useMeldingen: meldingHooks.useMeldingen,
  useMeldingActies: meldingHooks.useMeldingActies,
}))
vi.mock('@/onderdelen/recenteSpots', () => ({
  useRecenteSpots: () => ({ data: { spots: [{ messageId: 'film@test', titel: 'Recente film', datum: '2026-12-12T10:00:00Z' }] } }),
}))

describe('Meldingenpagina', () => {
  beforeEach(() => {
    meldingHooks.useMeldingen.mockReturnValue({ data: {
      meldingen: [{ id: 8, soort: 'treffer', ernst: 'info', titel: 'Dune gevonden', tekst: 'Er staat een release klaar.', tijd: '2026-12-08T10:00:00Z', link: '/detail/spot', gelezen: false, poster: null }],
      totaal: 1, ongelezen: 1, perSoort: { treffer: 1 },
    } })
    meldingHooks.useMeldingActies.mockReturnValue({ allesGelezen: vi.fn(() => Promise.resolve()), wisGelezen: vi.fn(() => Promise.resolve()), markeer: vi.fn(() => Promise.resolve()), verwijder: vi.fn(() => Promise.resolve()) })
  })

  it('toont meldingen en bouwt zoek- en gelezenfilters', () => {
    render(<MemoryRouter><MeldingenPagina /></MemoryRouter>)
    expect(screen.getByText('Dune gevonden')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Alles gelezen' })).toBeEnabled()
    fireEvent.change(screen.getByRole('searchbox', { name: 'Zoeken in meldingen' }), { target: { value: ' Dune ' } })
    fireEvent.change(screen.getByRole('combobox', { name: 'Gelezen of ongelezen' }), { target: { value: 'false' } })
    const zoekvraag = meldingHooks.useMeldingen.mock.calls.at(-1)?.[0] as string
    expect(zoekvraag).toContain('zoek=Dune')
    expect(zoekvraag).toContain('gelezen=false')
  })

  it('opent recente spots vanuit de link in het belmenu', () => {
    render(<MemoryRouter initialEntries={['/meldingen?tab=spots']}><MeldingenPagina /></MemoryRouter>)
    expect(screen.getByRole('link', { name: 'Recente film' })).toHaveAttribute('href', '/detail/film%40test')
    expect(screen.queryByText('Dune gevonden')).not.toBeInTheDocument()
  })
})
