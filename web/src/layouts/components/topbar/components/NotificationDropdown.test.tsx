import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { MemoryRouter } from 'react-router'
import NotificationDropdown from './NotificationDropdown'

const meldingsHooks = vi.hoisted(() => ({ useMeldingen: vi.fn(), useMeldingActies: vi.fn() }))

vi.mock('@/onderdelen/meldingen', () => ({
  ERNST: {},
  useMeldingen: meldingsHooks.useMeldingen,
  useMeldingActies: meldingsHooks.useMeldingActies,
}))

vi.mock('@tanstack/react-query', () => ({ useQuery: () => ({ data: { spots: [] } }) }))

describe('NotificationDropdown browsermeldingen', () => {
  beforeEach(() => {
    const waarden = new Map<string, string>()
    vi.stubGlobal('localStorage', {
      getItem: (sleutel: string) => waarden.get(sleutel) ?? null,
      setItem: (sleutel: string, waarde: string) => waarden.set(sleutel, waarde),
      removeItem: (sleutel: string) => waarden.delete(sleutel),
      clear: () => waarden.clear(),
    } as unknown as Storage)
    meldingsHooks.useMeldingen.mockReturnValue({ data: { meldingen: [], ongelezen: 0 } })
    meldingsHooks.useMeldingActies.mockReturnValue({ markeer: vi.fn() })
  })

  it('zet een melding direct uit en bewaart de nieuwe stand', () => {
    localStorage.setItem('nzbstreamer.browsermeldingen', JSON.stringify({ nieuweSpots: true, wensen: false }))
    vi.stubGlobal('Notification', { permission: 'granted', requestPermission: vi.fn() })
    render(<MemoryRouter><NotificationDropdown /></MemoryRouter>)
    fireEvent.click(screen.getByLabelText('Meldingen'))

    const schakelaar = screen.getByRole('checkbox', { name: 'Nieuwe spots' })
    expect(schakelaar).toBeChecked()
    fireEvent.click(schakelaar)

    expect(schakelaar).not.toBeChecked()
    expect(JSON.parse(localStorage.getItem('nzbstreamer.browsermeldingen') ?? '{}')).toEqual({ nieuweSpots: false, wensen: false })
  })

  it('vraagt toestemming direct aan bij inschakelen en bewaart pas na toestemming', async () => {
    const requestPermission = vi.fn(() => Promise.resolve('granted'))
    vi.stubGlobal('Notification', { permission: 'default', requestPermission })
    render(<MemoryRouter><NotificationDropdown /></MemoryRouter>)
    fireEvent.click(screen.getByLabelText('Meldingen'))

    const schakelaar = screen.getByRole('checkbox', { name: 'Gevonden wensen' })
    fireEvent.click(schakelaar)

    expect(requestPermission).toHaveBeenCalledOnce()
    await waitFor(() => expect(schakelaar).toBeChecked())
    expect(JSON.parse(localStorage.getItem('nzbstreamer.browsermeldingen') ?? '{}')).toEqual({ nieuweSpots: false, wensen: true })
  })
})
