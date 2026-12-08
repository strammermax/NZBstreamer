import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import Login from './index'

const aanmelding = vi.hoisted(() => ({ aanmelden: vi.fn(), naarStart: vi.fn(), useAanmelding: vi.fn() }))
vi.mock('@/onderdelen/aanmelding', () => aanmelding)

describe('aanmeldrechten', () => {
  it('biedt registratie aan wanneer er nog geen accounts zijn', () => {
    aanmelding.useAanmelding.mockReturnValue({ data: { accountsAan: false, aangemeld: false, naam: null, rol: null } })
    const client = new QueryClient()
    render(<QueryClientProvider client={client}><MemoryRouter><Login /></MemoryRouter></QueryClientProvider>)
    expect(screen.getByRole('link', { name: 'Maak het eerste account' })).toHaveAttribute('href', '/auth/register')
  })
})
