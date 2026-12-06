import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api } from '../api/client'
import { UsenetBeschikbaarheid } from './UsenetBeschikbaarheid'

const basis = { nzbId: 'nzb-a', getest: 100, ontbrekend: 0, wanneer: '2026-12-06T10:00:00Z', compleet: true, percentage: 100, alternatief: null }
const toon = (ui: React.ReactNode) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{ui}</QueryClientProvider>)
afterEach(() => { cleanup(); vi.restoreAllMocks(); window.location.hash = '' })

describe('Usenet-beschikbaarheid', () => {
  it('toont nooit gecontroleerd en de knop toont de uitslag na POST', async () => {
    vi.spyOn(api, 'spotNzb').mockResolvedValue({ id: 'nzb-aangemaakt', bestanden: [], video: null, wachtwoord: false })
    vi.spyOn(api, 'beschikbaarheidControleren').mockResolvedValue({ ...basis, compleet: false, percentage: 82, ontbrekend: 18, alternatief: null })
    toon(<UsenetBeschikbaarheid spotId="spot-a" />)
    expect(await screen.findByText('Nooit gecontroleerd')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Nu controleren' }))
    expect(await screen.findByText('82% aanwezig')).toBeInTheDocument()
    expect(screen.getByText('Er ontbreken stukken (PAR2 kan een deel herstellen)')).toBeInTheDocument()
    expect(api.spotNzb).toHaveBeenCalledWith('spot-a')
    expect(api.beschikbaarheidControleren).toHaveBeenCalledWith('nzb-aangemaakt')
    expect(screen.queryByRole('button', { name: /Neem / })).not.toBeInTheDocument()
  })

  it('biedt een andere release aan als die bestaat en opent de NZB', async () => {
    const alternatief = { messageId: 'spot-alt', titel: 'Kleinere versie', tag: '', poster: '', categorie: 0, subCats: [], grootte: 1, datum: '', spotterId: null }
    vi.spyOn(api, 'beschikbaarheid').mockResolvedValue({ ...basis, compleet: false, percentage: 70, ontbrekend: 30, alternatief })
    const ophalen = vi.spyOn(api, 'spotNzb').mockResolvedValue({ id: 'nzb-alt', bestanden: [], video: null, wachtwoord: false })
    toon(<UsenetBeschikbaarheid nzbId="nzb-a" />)
    fireEvent.click(await screen.findByRole('button', { name: 'Neem Kleinere versie' }))
    await waitFor(() => expect(window.location.hash).toBe('#/nzb/nzb-alt'))
    expect(ophalen).toHaveBeenCalledWith('spot-alt')
  })

  it('toont de complete status', async () => {
    vi.spyOn(api, 'beschikbaarheid').mockResolvedValue(basis)
    toon(<UsenetBeschikbaarheid nzbId="nzb-a" />)
    expect(await screen.findByText('Compleet · 100%')).toBeInTheDocument()
  })
})
