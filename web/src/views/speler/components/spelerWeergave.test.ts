import { afterEach, describe, expect, it, vi } from 'vitest'
import { bewaarLaadschermTransparantie, leesLaadschermTransparantie, STANDAARD_LAADTRANSPARANTIE } from './spelerWeergave'

describe('transparantie laadscherm', () => {
  afterEach(() => vi.restoreAllMocks())

  it('gebruikt 45 procent standaard en bewaart geldige waarden', () => {
    const waarden = new Map<string, string>()
    vi.stubGlobal('localStorage', {
      getItem: (sleutel: string) => waarden.get(sleutel) ?? null,
      setItem: (sleutel: string, waarde: string) => waarden.set(sleutel, waarde),
    } as unknown as Storage)
    expect(leesLaadschermTransparantie()).toBe(STANDAARD_LAADTRANSPARANTIE)
    bewaarLaadschermTransparantie(70)
    expect(leesLaadschermTransparantie()).toBe(70)
  })

  it('begrensd ongeldige waarden en herstelt ongeldige opslag naar standaard', () => {
    const waarden = new Map<string, string>()
    vi.stubGlobal('localStorage', {
      getItem: (sleutel: string) => waarden.get(sleutel) ?? null,
      setItem: (sleutel: string, waarde: string) => waarden.set(sleutel, waarde),
    } as unknown as Storage)
    bewaarLaadschermTransparantie(100)
    expect(leesLaadschermTransparantie()).toBe(85)
    waarden.set('nzbstreamer.speler.laaddoorschijn', 'NaN')
    expect(leesLaadschermTransparantie()).toBe(STANDAARD_LAADTRANSPARANTIE)
  })

  it('blijft werken als browseropslag ontbreekt of geblokkeerd is', () => {
    vi.stubGlobal('localStorage', undefined)
    expect(leesLaadschermTransparantie()).toBe(STANDAARD_LAADTRANSPARANTIE)
    expect(() => bewaarLaadschermTransparantie(60)).not.toThrow()
  })
})
