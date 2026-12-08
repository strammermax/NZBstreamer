import { describe, expect, it } from 'vitest'
import { isNieuweSpot } from './spotNieuw'

describe('nieuwe spots', () => {
  it('markeert alleen spots uit het afgelopen etmaal', () => {
    const nu = Date.parse('2026-12-08T12:00:00Z')
    expect(isNieuweSpot('2026-12-08T11:00:00Z', nu)).toBe(true)
    expect(isNieuweSpot('2026-12-07T11:00:00Z', nu)).toBe(false)
    expect(isNieuweSpot('ongeldige datum', nu)).toBe(false)
  })
})
