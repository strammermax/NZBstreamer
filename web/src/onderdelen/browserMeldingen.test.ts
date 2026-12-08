import { describe, expect, it } from 'vitest'
import { nieuweSpotIds, schrijfBrowserMeldingInstellingen, leesBrowserMeldingInstellingen } from './browserMeldingen'

describe('bureaubladmeldingen', () => {
  it('vindt alleen spots die sinds de vorige controle verschenen', () => {
    expect(nieuweSpotIds(['nieuw', 'bekend'], new Set(['bekend']))).toEqual(['nieuw'])
  })

  it('bewaart de twee keuzes zonder ze standaard aan te zetten', () => {
    const geheugen = new Map<string, string>()
    const origineel = Object.getOwnPropertyDescriptor(globalThis, 'localStorage')
    Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: {
      getItem: (key: string) => geheugen.get(key) ?? null,
      setItem: (key: string, value: string) => geheugen.set(key, value),
    } })
    try {
      expect(leesBrowserMeldingInstellingen()).toEqual({ nieuweSpots: false, wensen: false })
      schrijfBrowserMeldingInstellingen({ nieuweSpots: true, wensen: false })
      expect(leesBrowserMeldingInstellingen()).toEqual({ nieuweSpots: true, wensen: false })
    } finally {
      if (origineel) Object.defineProperty(globalThis, 'localStorage', origineel)
      else Reflect.deleteProperty(globalThis, 'localStorage')
    }
  })
})
