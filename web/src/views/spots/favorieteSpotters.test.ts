import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { leesFavorieteSpotters, schrijfFavorieteSpotters, wisselFavorieteSpotter } from './favorieteSpotters'

const opslag = new Map<string, string>()
const origineel = Object.getOwnPropertyDescriptor(globalThis, 'localStorage')
beforeEach(() => {
  opslag.clear()
  Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: {
    getItem: (key: string) => opslag.get(key) ?? null,
    setItem: (key: string, value: string) => opslag.set(key, value),
    clear: () => opslag.clear(),
  } })
})
afterEach(() => {
  if (origineel) Object.defineProperty(globalThis, 'localStorage', origineel)
  else Reflect.deleteProperty(globalThis, 'localStorage')
})

describe('favoriete spotters', () => {
  it('bewaart, verwijdert, dedupliceert en valideert sleutel-id’s', () => {
    schrijfFavorieteSpotters(['S1', 'S1', '../pad'])
    expect(leesFavorieteSpotters()).toEqual(['S1'])
    expect(wisselFavorieteSpotter(['S1'], 'S1')).toEqual([])
    expect(wisselFavorieteSpotter([], 'S2')).toEqual(['S2'])
  })

  it('leest ongeldige JSON veilig als een lege lijst', () => {
    globalThis.localStorage.setItem('nzbstreamer-favoriete-spotters', '{')
    expect(leesFavorieteSpotters()).toEqual([])
  })
})
