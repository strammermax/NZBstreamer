// Gemaakt door de PC (lokaal model devstral:24b); nog te controleren door Claude of Codex.
import { render, screen, fireEvent } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { MemoryRouter } from 'react-router'
import ThemeToggler from './ThemeToggler'
import { useLayoutContext } from '@/context/useLayoutContext'

vi.mock('@/context/useLayoutContext', () => ({
  useLayoutContext: vi.fn(),
}))

vi.mock('@/helpers', () => ({
  basePath: '/base',
}))

describe('ThemeToggler', () => {
  it('toont de zon-icoon in dark mode', () => {
    vi.mocked(useLayoutContext).mockReturnValue({ theme: 'dark', changeTheme: vi.fn() } as unknown as ReturnType<typeof useLayoutContext>)
    render(
      <MemoryRouter>
        <ThemeToggler />
      </MemoryRouter>
    )
    expect(screen.getByRole('button')).toHaveAttribute('class', 'btn btn-system')
    expect(screen.getByRole('button').firstChild).toHaveAttribute('class', 'sa-icon sa-icon-2x sa-mode-light')
    expect(screen.getByRole('button').firstChild!.firstChild).toHaveAttribute('href', '/base/icons/sprite.svg#sun')
  })

  it('toont de maan-icoon in light mode', () => {
    vi.mocked(useLayoutContext).mockReturnValue({ theme: 'light', changeTheme: vi.fn() } as unknown as ReturnType<typeof useLayoutContext>)
    render(
      <MemoryRouter>
        <ThemeToggler />
      </MemoryRouter>
    )
    expect(screen.getByRole('button')).toHaveAttribute('class', 'btn btn-system')
    expect(screen.getByRole('button').firstChild).toHaveAttribute('class', 'sa-icon sa-icon-2x sa-mode-dark')
    expect(screen.getByRole('button').firstChild!.firstChild).toHaveAttribute('href', '/base/icons/sprite.svg#moon')
  })

  it('wisselt naar light mode als dark mode is', () => {
    const changeTheme = vi.fn()
    vi.mocked(useLayoutContext).mockReturnValue({ theme: 'dark', changeTheme } as unknown as ReturnType<typeof useLayoutContext>)
    render(
      <MemoryRouter>
        <ThemeToggler />
      </MemoryRouter>
    )
    fireEvent.click(screen.getByRole('button'))
    expect(changeTheme).toHaveBeenCalledWith('light')
  })

  it('wisselt naar dark mode als light mode is', () => {
    const changeTheme = vi.fn()
    vi.mocked(useLayoutContext).mockReturnValue({ theme: 'light', changeTheme } as unknown as ReturnType<typeof useLayoutContext>)
    render(
      <MemoryRouter>
        <ThemeToggler />
      </MemoryRouter>
    )
    fireEvent.click(screen.getByRole('button'))
    expect(changeTheme).toHaveBeenCalledWith('dark')
  })
})

