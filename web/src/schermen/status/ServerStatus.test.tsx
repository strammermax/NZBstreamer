import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ServerStatus } from './ServerStatus'

function toon() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><ServerStatus /></QueryClientProvider>)
}

afterEach(() => vi.unstubAllGlobals())

describe('ServerStatus', () => {
  it('toont ok met versie', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify({ status: 'ok', versie: '1.2.3' }))))
    toon()
    expect(await screen.findByText('Server: ok (v1.2.3)')).toBeInTheDocument()
  })

  it('toont fout als de server weg is', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response('', { status: 503 })))
    toon()
    expect(await screen.findByText('Server: niet bereikbaar')).toBeInTheDocument()
  })
})
