import { describe, expect, it } from 'vitest'
import { menuItems } from '@/layouts/components/data'
import { menuVoorRol } from './menuFilter'

describe('downloadoverzicht in navigatie', () => {
  it('verbergt Downloads en Gebruikers alleen voor gewone gebruikers', () => {
    expect(menuVoorRol(menuItems, true).map(x => x.key)).not.toContain('downloads')
    expect(menuVoorRol(menuItems, true).map(x => x.key)).not.toContain('gebruikers')
    expect(menuVoorRol(menuItems, false).map(x => x.key)).toContain('downloads')
  })
})
