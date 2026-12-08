import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api, ApiFout } from '@/api/client'
import { BibliotheekKnop } from './BibliotheekKnop'

describe('BibliotheekKnop-hint', () => {
  afterEach(() => vi.restoreAllMocks())

  it('toont en laat de instellingenpopover sluiten bij ontbrekende instellingen', async () => {
    vi.spyOn(api, 'bibliotheek').mockResolvedValue([])
    vi.spyOn(api, 'bibliotheekToevoegen').mockRejectedValue(new ApiFout(409, 'Stel eerst de bibliotheekmap en het serveradres in.'))
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><BibliotheekKnop nzbId="nzb-1" /></QueryClientProvider>)

    fireEvent.click(screen.getByRole('button', { name: 'In bibliotheek' }))

    const popover = await screen.findByRole('dialog', { name: 'Bibliotheek instellen' })
    expect(popover).toHaveTextContent('Stel eerst de bibliotheekmap en het serveradres in.')
    expect(screen.getByRole('link', { name: 'Naar Instellingen → Bibliotheek' })).toHaveAttribute('href', '#/instellingen?tab=bibliotheek')
    fireEvent.click(screen.getByRole('button', { name: 'Bibliotheekhint sluiten' }))
    await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Bibliotheek instellen' })).not.toBeInTheDocument())
  })
})
