import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { STANDAARD_WEERGAVE } from '@/views/spots/filterState/weergaveInstellingen'
import SpotTabel from './SpotTabel'
import type { Spot } from './types'

vi.mock('./useNzbActie', () => ({ useNzbActie: () => ({ doe: vi.fn(), bezig: false, melding: null }) }))
vi.mock('./SpotDownloadKnoppen', () => ({ default: () => null }))
vi.mock('@/onderdelen/PluginActieKnoppen', () => ({ default: () => null }))

const spot = { messageId: 'film@test', titel: 'Proeffilm 2026', poster: 'Spotter', spotterId: null, datum: '2026-12-01T00:00:00Z', grootte: 1_000_000, categorie: 0, subCats: [] } as unknown as Spot

describe('SpotTabel', () => {
  it('toont TMDB-overzicht onder de titel zonder een aparte kolom', () => {
    render(<MemoryRouter><SpotTabel weergave={STANDAARD_WEERGAVE} zetWeergave={() => {}} spots={[spot]} info={{ 'film@test': { waardering: 7.5, overview: 'Een korte filmbeschrijving.' } }} bewaard={new Set()} favorieteSpotters={[]} sab={false} wisselBewaard={() => {}} wisselSpotter={() => {}} /></MemoryRouter>)
    expect(screen.getByText('Een korte filmbeschrijving.')).toBeInTheDocument()
  })
})
