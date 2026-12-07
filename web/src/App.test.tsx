import { HashRouter } from 'react-router'
import { LayoutProvider } from './sa/context/useLayoutContext'
import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

describe('sneltoetshulp', () => {
  afterEach(() => { cleanup(); vi.unstubAllGlobals() })

  it('? opent de hulp; Escape sluit en herstelt focus', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: false, status: 404, json: async () => ({ melding: 'Niet gevonden' }) })))
    render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><HashRouter><LayoutProvider><App /></LayoutProvider></HashRouter></QueryClientProvider>)
    const openen = await screen.findByRole('button', { name: 'Sneltoetshulp openen' })
    openen.focus()
    fireEvent.keyDown(window, { key: '?' })
    const dialoog = await screen.findByRole('dialog', { name: 'Sneltoetsen' })
    expect(dialoog).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Sneltoetshulp sluiten' })).toHaveFocus()
    fireEvent.keyDown(screen.getByRole('button', { name: 'Sneltoetshulp sluiten' }), { key: 'Escape' })
    expect(screen.queryByRole('dialog', { name: 'Sneltoetsen' })).not.toBeInTheDocument()
    expect(openen).toHaveFocus()
  })
})

describe('mobiele navigatie', () => {
  afterEach(() => { cleanup(); vi.unstubAllGlobals() })

  it('toont op smalle breedte een menuknop en klapt de zijbalk open', async () => {
    vi.stubGlobal('matchMedia', vi.fn(() => ({ matches: true, media: '(max-width: 760px)', addEventListener: vi.fn(), removeEventListener: vi.fn() })))
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: false, status: 404, json: async () => ({ melding: 'Niet gevonden' }) })))
    render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><HashRouter><LayoutProvider><App /></LayoutProvider></HashRouter></QueryClientProvider>)
    const openen = await screen.findByRole('button', { name: 'Navigatiemenu openen' })
    expect(screen.queryByRole('complementary', { name: 'Navigatie' })).not.toBeInTheDocument()
    fireEvent.click(openen)
    expect(screen.getByRole('complementary', { name: 'Navigatie' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Navigatiemenu sluiten' })).toHaveAttribute('aria-expanded', 'true')
  })
})
