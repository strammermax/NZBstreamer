import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { Bibliotheek } from './Bibliotheek'

const item = { nzbId: 'nzb/one', titel: 'Film (2024)', pad: 'Films/Film/Film.strm', toegevoegd: '2026-12-06T10:00:00Z' }
afterEach(() => { cleanup(); vi.restoreAllMocks() })

function toon() {
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><Bibliotheek /></QueryClientProvider>)
}

describe('Bibliotheek', () => {
  it('toont titel en pad en verwijdert een item uit de lijst', async () => {
    let items = [item]
    vi.spyOn(api, 'bibliotheek').mockImplementation(async () => items)
    const verwijderen = vi.spyOn(api, 'bibliotheekVerwijderen').mockImplementation(async () => { items = [] })
    toon()
    expect(await screen.findByText('Film (2024)')).toBeInTheDocument()
    expect(screen.getByText(item.pad)).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Verwijderen' }))
    await waitFor(() => expect(verwijderen.mock.calls[0]?.[0]).toBe('nzb/one'))
    expect(await screen.findByText('Er staan nog geen films of afleveringen in de bibliotheek.')).toBeInTheDocument()
  })
})
