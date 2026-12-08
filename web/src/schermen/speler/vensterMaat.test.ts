import { describe, expect, it } from 'vitest'
import { bewaarVensterMaten, leesVensterMaten } from './vensterMaat'

describe('venstermaten', () => {
  it('gebruikt volledig scherm als standaard en negeert maten buiten bereik', () => {
    const data = new Map<string, string>()
    const origineel = Object.getOwnPropertyDescriptor(globalThis, 'localStorage')
    Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: { getItem: (key: string) => data.get(key) ?? null, setItem: (key: string, value: string) => data.set(key, value) } })
    try {
      expect(leesVensterMaten()).toEqual({ speler: 100, lezer: 100 })
      bewaarVensterMaten({ speler: 80, lezer: 70 })
      expect(leesVensterMaten()).toEqual({ speler: 80, lezer: 70 })
      data.set('nzbstreamer.venster-maten', '{"speler":10,"lezer":95}')
      expect(leesVensterMaten()).toEqual({ speler: 100, lezer: 95 })
    } finally {
      if (origineel) Object.defineProperty(globalThis, 'localStorage', origineel)
      else Reflect.deleteProperty(globalThis, 'localStorage')
    }
  })
})
