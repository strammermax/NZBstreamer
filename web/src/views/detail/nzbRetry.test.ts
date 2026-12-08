import { describe, expect, it } from 'vitest'
import { ApiFout } from '@/api/client'
import { nzbOpnieuwProberen } from './nzbRetry'

describe('NZB-ophalen opnieuw proberen', () => {
  it('herhaalt netwerkfouten en tijdelijke HTTP-fouten maximaal twee keer', () => {
    expect(nzbOpnieuwProberen(0, new TypeError('network'))).toBe(true)
    expect(nzbOpnieuwProberen(1, new ApiFout(503, 'tijdelijk'))).toBe(true)
    expect(nzbOpnieuwProberen(0, new ApiFout(429, 'te veel verzoeken'))).toBe(true)
    expect(nzbOpnieuwProberen(2, new TypeError('network'))).toBe(false)
  })

  it('herhaalt geen permanente clientfouten', () => {
    expect(nzbOpnieuwProberen(0, new ApiFout(404, 'niet gevonden'))).toBe(false)
  })
})
