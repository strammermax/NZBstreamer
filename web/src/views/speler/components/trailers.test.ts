import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { bewaarGezieneTrailer, leesGezieneTrailers, magTrailerStarten } from './trailers'

describe('bioscooptrailers tijdens wachten', () => {
  const data = new Map<string, string>()
  const origineel = Object.getOwnPropertyDescriptor(globalThis, 'localStorage')
  beforeEach(() => {
    data.clear()
    Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: { getItem: (key: string) => data.get(key) ?? null, setItem: (key: string, value: string) => data.set(key, value) } })
  })
  afterEach(() => {
    if (origineel) Object.defineProperty(globalThis, 'localStorage', origineel)
    else Reflect.deleteProperty(globalThis, 'localStorage')
  })

  it('start alleen een trailer met minstens twee minuten wachttijd', () => {
    expect(magTrailerStarten(119)).toBe(false)
    expect(magTrailerStarten(120)).toBe(true)
    expect(magTrailerStarten(null)).toBe(false)
  })

  it('bewaart geziene trailer-id’s zonder dubbelen', () => {
    bewaarGezieneTrailer('abc123')
    bewaarGezieneTrailer('abc123')
    bewaarGezieneTrailer('def456')
    expect(leesGezieneTrailers()).toEqual(['abc123', 'def456'])
  })
})
