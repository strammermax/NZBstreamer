import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import { haal } from '@/api/client'
import WensMeldingen from './WensMeldingen'

vi.mock('@/api/client', () => ({ haal: vi.fn() }))

describe('Wensmeldingen geheimen', () => {
  it('stuurt lege geheimvelden als behouden en vereist expliciet wissen', async () => {
    vi.mocked(haal).mockImplementation(async <T,>(pad: string) => {
      if (pad === '/api/instellingen/wensen-meldingen') return {
        email: { aan: true, host: 'smtp.test', poort: 587, gebruiker: 'user', afzender: 'a@test', geadresseerde: 'b@test', tls: true, sleutelIngesteld: true },
        telegram: { aan: false, botTokenIngesteld: true, chatIdIngesteld: true },
      } as T
      return undefined as T
    })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><WensMeldingen /></QueryClientProvider>)
    expect(await screen.findAllByPlaceholderText('Ingesteld; leeg laten om te behouden')).toHaveLength(3)
    fireEvent.click(screen.getByRole('button', { name: 'Meldingsinstellingen opslaan' }))
    await waitFor(() => expect(haal).toHaveBeenCalledWith('/api/instellingen/wensen-meldingen', expect.objectContaining({ method: 'PUT', body: expect.stringContaining('"smtpWachtwoord":null') })))
    expect(screen.getByText('SMTP-wachtwoord wissen')).toBeVisible()
  })
})
