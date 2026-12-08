import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it } from 'vitest'
import AppMenu from './AppMenu'

const menu = [
  { key: 'i', label: 'Instellingen', children: [
    { key: 'v', label: 'Verbindingen', url: '/instellingen' },
    { key: 'g', label: 'Geblokkeerd', url: '/instellingen?tab=geblokkeerd' },
  ] },
]

const actief = (adres: string) => {
  render(<MemoryRouter initialEntries={[adres]}><AppMenu menuItems={menu} openKeys={new Set(['i'])} /></MemoryRouter>)
  return screen.getAllByRole('link').filter((l) => l.classList.contains('active')).map((l) => l.textContent)
}

describe('Menu', () => {
  it('selecteert alleen het gekozen tabblad', () => {
    expect(actief('/instellingen?tab=geblokkeerd')).toEqual(['Geblokkeerd'])
  })

  it('selecteert Verbindingen op het adres zonder tabblad', () => {
    expect(actief('/instellingen')).toEqual(['Verbindingen'])
  })
})
