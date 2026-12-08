import { describe, expect, it } from 'vitest'
import { paginaMetPaginatoets } from './paginatoets'

describe('spots bladeren met Page Up en Page Down', () => {
  it('gaat naar een beschikbare pagina en blijft binnen de grenzen', () => {
    expect(paginaMetPaginatoets('PageDown', 2, true)).toBe(3)
    expect(paginaMetPaginatoets('PageDown', 2, false)).toBe(2)
    expect(paginaMetPaginatoets('PageUp', 2, true)).toBe(1)
    expect(paginaMetPaginatoets('PageUp', 1, true)).toBe(1)
    expect(paginaMetPaginatoets('Enter', 2, true)).toBe(2)
  })
})
