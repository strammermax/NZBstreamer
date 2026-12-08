import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import AanmeldKaart, { Veld } from './AanmeldKaart'

describe('AanmeldKaart', () => {
  it('verstuurd het formulier en toont serverfouten', () => {
    const verstuur = vi.fn()
    const { rerender } = render(<AanmeldKaart titel="Aanmelden" uitleg="Account" knop="Aanmelden" bezig={false} fout="" verstuur={verstuur}>
      <Veld id="naam" label="Naam" value="" autoComplete="username" onChange={vi.fn()} required />
    </AanmeldKaart>)
    fireEvent.change(screen.getByLabelText('Naam'), { target: { value: 'gebruiker' } })
    fireEvent.submit(screen.getByRole('button', { name: 'Aanmelden' }).closest('form')!)
    expect(verstuur).toHaveBeenCalledOnce()

    rerender(<AanmeldKaart titel="Aanmelden" uitleg="Account" knop="Aanmelden" bezig={false} fout="Ongeldige aanmelding" verstuur={verstuur}><p>Inhoud</p></AanmeldKaart>)
    expect(screen.getByText('Ongeldige aanmelding')).toBeVisible()
  })

  it('schakelt verzenden uit tijdens verwerking', () => {
    render(<AanmeldKaart titel="Aanmelden" uitleg="Account" knop="Aanmelden" bezig fout="" verstuur={vi.fn()}><p>Inhoud</p></AanmeldKaart>)
    expect(screen.getByRole('button', { name: 'Even wachten…' })).toBeDisabled()
  })
})
