// Gemaakt door de PC (lokaal model devstral:24b); nog te controleren door Claude of Codex.
import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { MemoryRouter } from 'react-router'
import ConfirmModal from './ConfirmModal'

describe('ConfirmModal', () => {
  it('toont de modal wanneer show waar is', () => {
    render(
      <MemoryRouter>
        <ConfirmModal
          show={true}
          title="Test Titel"
          message="Test Bericht"
          onConfirm={vi.fn()}
          onCancel={vi.fn()}
        />
      </MemoryRouter>
    )
    expect(screen.getByText('Test Titel')).toBeInTheDocument()
    expect(screen.getByText('Test Bericht')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Confirm' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeInTheDocument()
  })

  it('verbergt de modal wanneer show vals is', () => {
    render(
      <MemoryRouter>
        <ConfirmModal
          show={false}
          title="Test Titel"
          message="Test Bericht"
          onConfirm={vi.fn()}
          onCancel={vi.fn()}
        />
      </MemoryRouter>
    )
    expect(screen.queryByText('Test Titel')).not.toBeInTheDocument()
    expect(screen.queryByText('Test Bericht')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Confirm' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancel' })).not.toBeInTheDocument()
  })

  it('roept onConfirm aan bij het klikken op de bevestigingsknop', () => {
    const handleConfirm = vi.fn()
    render(
      <MemoryRouter>
        <ConfirmModal
          show={true}
          title="Test Titel"
          message="Test Bericht"
          onConfirm={handleConfirm}
          onCancel={vi.fn()}
        />
      </MemoryRouter>
    )
    fireEvent.click(screen.getByRole('button', { name: 'Confirm' }))
    expect(handleConfirm).toHaveBeenCalled()
  })

  it('roept onCancel aan bij het klikken op de annuleerknop', () => {
    const handleCancel = vi.fn()
    render(
      <MemoryRouter>
        <ConfirmModal
          show={true}
          title="Test Titel"
          message="Test Bericht"
          onConfirm={vi.fn()}
          onCancel={handleCancel}
        />
      </MemoryRouter>
    )
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(handleCancel).toHaveBeenCalled()
  })

  it('toont de juiste knopteksten', () => {
    render(
      <MemoryRouter>
        <ConfirmModal
          show={true}
          title="Test Titel"
          message="Test Bericht"
          confirmText="Bekrachtig"
          cancelText="Annuleer"
          onConfirm={vi.fn()}
          onCancel={vi.fn()}
        />
      </MemoryRouter>
    )
    expect(screen.getByRole('button', { name: 'Bekrachtig' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Annuleer' })).toBeInTheDocument()
  })

  it('toont de knop met de juiste variant', () => {
    render(
      <MemoryRouter>
        <ConfirmModal
          show={true}
          title="Test Titel"
          message="Test Bericht"
          variant="danger"
          onConfirm={vi.fn()}
          onCancel={vi.fn()}
        />
      </MemoryRouter>
    )
    const confirmButton = screen.getByRole('button', { name: 'Confirm' })
    expect(confirmButton).toHaveClass('btn-danger')
  })
})
