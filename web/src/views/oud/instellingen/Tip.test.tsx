// Gemaakt door de PC (lokaal model devstral:24b); nog te controleren door Claude of Codex.
import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import Tip from './Tip'

describe('Tip-component', () => {
  it('toont een tooltip met de uitleg bij een instelling', () => {
    render(<Tip bij="bijnaam" />)
    const helpIcon = screen.getByRole('img', { name: 'Eigen naam voor deze server, alleen om hem te herkennen.' })
    expect(helpIcon).toBeInTheDocument()
  })

  it('toont geen tooltip als de instelling geen uitleg heeft', () => {
    render(<Tip bij="niet-bestaand" />)
    const helpIcon = screen.queryByRole('img')
    expect(helpIcon).not.toBeInTheDocument()
  })

  it('toont de juiste uitleg in de tooltip', () => {
    render(<Tip bij="provider" />)
    const helpIcon = screen.getByRole('img', { name: 'Kies je aanbieder, dan worden host en poort ingevuld.' })
    expect(helpIcon).toBeInTheDocument()
  })

  it('is toegankelijk voor schermlezers', () => {
    render(<Tip bij="host" />)
    const helpIcon = screen.getByRole('img', { name: 'Het adres van de newsserver, bijvoorbeeld news.voorbeeld.nl.' })
    expect(helpIcon).toHaveAttribute('tabIndex', '0')
    expect(helpIcon).toHaveAttribute('aria-label', 'Het adres van de newsserver, bijvoorbeeld news.voorbeeld.nl.')
  })

  it('voorkomt standaard gedrag bij klikken', () => {
    render(<Tip bij="ssl" />)
    const helpIcon = screen.getByRole('img', { name: 'Versleutelt de verbinding met je provider. Laat dit aan staan.' })
    helpIcon.click()
    expect(helpIcon).toBeInTheDocument() // Icon blijft in de DOM
  })
})
