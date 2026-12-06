import { afterEach, describe, expect, it } from 'vitest'
import { leesWeergave, STANDAARD_WEERGAVE, schrijfWeergave, WEERGAVE_SLEUTEL } from './weergaveInstellingen'

afterEach(() => localStorage.removeItem(WEERGAVE_SLEUTEL))

describe('weergave-instellingen', () => {
  it('gebruikt de standaardwaarden bij kapotte opslag', () => {
    localStorage.setItem(WEERGAVE_SLEUTEL, '{kapot')
    expect(leesWeergave()).toEqual(STANDAARD_WEERGAVE)
  })

  it('leest waarden met een bekende versie en vult ontbrekende velden aan', () => {
    localStorage.setItem(WEERGAVE_SLEUTEL, JSON.stringify({ versie: 1, perPagina: 100, hoofdcategorieen: { beeld: false } }))
    expect(leesWeergave()).toMatchObject({ perPagina: 100, hoofdcategorieen: { beeld: false, geluid: true }, gegroepeerd: true })
  })

  it('schrijft de instellingen onder één sleutel', () => {
    const waarde = { ...STANDAARD_WEERGAVE, perPagina: 25 as const }
    schrijfWeergave(waarde)
    expect(JSON.parse(localStorage.getItem(WEERGAVE_SLEUTEL) ?? '{}')).toEqual(waarde)
    expect(localStorage.getItem('nzbstreamer.spots.gegroepeerd')).toBeNull()
  })
})
