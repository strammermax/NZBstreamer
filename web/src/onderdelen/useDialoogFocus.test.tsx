import { fireEvent, render, screen } from '@testing-library/react'
import { useRef, useState } from 'react'
import { describe, expect, it } from 'vitest'
import { useDialoogFocus } from './useDialoogFocus'

function Demo({ gesloten }: { gesloten: () => void }) {
  const dialoog = useRef<HTMLElement | null>(null)
  useDialoogFocus(dialoog, gesloten)
  return <section ref={dialoog} role="dialog" aria-modal="true" tabIndex={-1}>
    <button>Sluiten</button><button>Laatste</button>
  </section>
}

function Gast() {
  const [open, zetOpen] = useState(false)
  return <><button onClick={() => zetOpen(true)}>Open</button>{open && <Demo gesloten={() => zetOpen(false)} />}</>
}

describe('modale focus', () => {
  it('zet focus in de dialoog, houdt Tab binnen, sluit met Escape en herstelt focus', () => {
    render(<Gast />)
    const openen = screen.getByRole('button', { name: 'Open' })
    openen.focus()
    fireEvent.click(openen)
    const sluiten = screen.getByRole('button', { name: 'Sluiten' })
    const laatste = screen.getByRole('button', { name: 'Laatste' })
    expect(sluiten).toHaveFocus()
    fireEvent.keyDown(sluiten, { key: 'Tab', shiftKey: true })
    expect(laatste).toHaveFocus()
    fireEvent.keyDown(laatste, { key: 'Tab' })
    expect(sluiten).toHaveFocus()
    fireEvent.keyDown(sluiten, { key: 'Escape' })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(openen).toHaveFocus()
  })
})
