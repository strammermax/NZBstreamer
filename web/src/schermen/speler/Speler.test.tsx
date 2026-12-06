import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Speler } from './Speler'

describe('wachtwoord in de speler', () => {
  let fetchMock: ReturnType<typeof vi.fn>

  beforeEach(() => {
    fetchMock = vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      const fout = url.includes('?wachtwoord=')
        ? { melding: 'Het wachtwoord klopt niet.', wachtwoordNodig: true }
        : { melding: 'Dit archief heeft een wachtwoord.', wachtwoordNodig: true }
      return {
        ok: url.includes('/api/nzb/'),
        json: async () => url.includes('/api/nzb/')
          ? { id: 'release-1', bestanden: [], video: null, wachtwoord: false }
          : fout,
      }
    })
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => { cleanup(); vi.unstubAllGlobals() })

  async function vraagWachtwoord() {
    const video = render(<Speler releaseId="release-1" />).container.querySelector('video')!
    fireEvent.error(video)
    expect(await screen.findByLabelText(/Dit archief heeft een wachtwoord/)).toBeInTheDocument()
    return video
  }

  it('vraagt om een wachtwoord als de server dat nodig heeft', async () => {
    await vraagWachtwoord()
    expect(screen.getByRole('button', { name: 'Afspelen' })).toBeDisabled()
  })

  it('zet het wachtwoord in de video- en VLC-stream-URL', async () => {
    await vraagWachtwoord()
    fireEvent.change(screen.getByLabelText(/Dit archief heeft een wachtwoord/), { target: { value: 'geheim woord' } })
    fireEvent.click(screen.getByRole('button', { name: 'Afspelen' }))

    await waitFor(() => expect(document.querySelector('video')).toHaveAttribute('src', '/api/stream/release-1?wachtwoord=geheim%20woord'))
    fireEvent.click(screen.getByRole('button', { name: /kopieer stream-URL/i }))
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('/api/stream/release-1?wachtwoord=geheim%20woord'))
  })

  it('toont een fout wachtwoord en leegt het invoerveld', async () => {
    await vraagWachtwoord()
    const invoer = screen.getByLabelText(/Dit archief heeft een wachtwoord/)
    fireEvent.change(invoer, { target: { value: 'fout' } })
    fireEvent.click(screen.getByRole('button', { name: 'Afspelen' }))
    fireEvent.error(document.querySelector('video')!)

    expect(await screen.findByRole('alert')).toHaveTextContent('Het wachtwoord klopt niet.')
    expect(screen.getByLabelText(/Dit archief heeft een wachtwoord/)).toHaveValue('')
  })
})
