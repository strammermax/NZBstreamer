import { render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { api } from '@/api/client'
import { STANDAARD_WEERGAVE, schrijfWeergave } from '@/views/spots/filterState/weergaveInstellingen'
import { UsenetBeschikbaarheid } from './UsenetBeschikbaarheid'

describe('UsenetBeschikbaarheid-instelling', () => {
  afterEach(() => vi.restoreAllMocks())

  it('blijft verborgen tot de voorkeur wordt aangezet en toont daarna de controle', async () => {
    const waarden = new Map<string, string>()
    vi.stubGlobal('localStorage', {
      getItem: (sleutel: string) => waarden.get(sleutel) ?? null,
      setItem: (sleutel: string, waarde: string) => waarden.set(sleutel, waarde),
    } as unknown as Storage)
    vi.spyOn(api, 'beschikbaarheid').mockResolvedValue({ nzbId: 'nzb-1', getest: 10, ontbrekend: 0, wanneer: '2026-12-08T10:00:00Z', compleet: true, percentage: 100, alternatief: null })
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(<QueryClientProvider client={client}><UsenetBeschikbaarheid nzbId="nzb-1" /></QueryClientProvider>)
    expect(screen.queryByRole('button', { name: 'Nu controleren' })).not.toBeInTheDocument()

    schrijfWeergave({ ...STANDAARD_WEERGAVE, toonBeschikbaarheid: true })

    expect(await screen.findByRole('button', { name: 'Nu controleren' })).toBeVisible()
    await waitFor(() => expect(api.beschikbaarheid).toHaveBeenCalledWith('nzb-1'))
    expect(screen.getByText('Compleet · 100%')).toBeVisible()
    schrijfWeergave({ ...STANDAARD_WEERGAVE, toonBeschikbaarheid: false })
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Nu controleren' })).not.toBeInTheDocument())
  })
})
