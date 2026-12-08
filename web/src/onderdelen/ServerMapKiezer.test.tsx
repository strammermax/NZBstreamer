import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { haal } from '@/api/client'
import ServerMapKiezer from './ServerMapKiezer'

vi.mock('@/api/client', () => ({ haal: vi.fn() }))

describe('ServerMapKiezer', () => {
  it('navigeert door servermappen en geeft de gekozen map terug', async () => {
    const onChange = vi.fn()
    vi.mocked(haal).mockResolvedValueOnce({ huidig: null, boven: null, mappen: ['C:\\'] })
      .mockResolvedValueOnce({ huidig: 'C:\\', boven: null, mappen: ['C:\\Media'] })
      .mockResolvedValueOnce({ huidig: 'C:\\Media', boven: 'C:\\', mappen: [] })
    render(<ServerMapKiezer id="map" value="" onChange={onChange} />)
    fireEvent.click(screen.getByRole('button', { name: 'Bladeren…' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Openen' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Openen' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Deze map gebruiken' }))
    expect(onChange).toHaveBeenCalledWith('C:\\Media')
  })
})
