// Gemaakt door de PC (lokaal model devstral:24b); nog te controleren door Claude of Codex.
import { describe, expect, it } from 'vitest'
import { CATEGORIEEN, type ZoekvraagUi } from './categorieen'

describe('Categorieen', () => {
  it('bevat de juiste categorieën met de correcte waarden', () => {
    expect(CATEGORIEEN).toHaveLength(7)

    const categorieenMap = new Map(CATEGORIEEN.map(cat => [cat.id, cat]))

    expect(categorieenMap.get('beeld')).toEqual({ id: 'beeld', naam: 'Films', icoon: '🎬' })
    expect(categorieenMap.get('series')).toEqual({ id: 'series', naam: 'Series', icoon: '📺' })
    expect(categorieenMap.get('muziek')).toEqual({ id: 'muziek', naam: 'Muziek', icoon: '🎵' })
    expect(categorieenMap.get('spellen')).toEqual({ id: 'spellen', naam: 'Spellen', icoon: '🎮' })
    expect(categorieenMap.get('applicaties')).toEqual({ id: 'applicaties', naam: 'Apps', icoon: '💻' })
    expect(categorieenMap.get('boeken')).toEqual({ id: 'boeken', naam: 'Boeken', icoon: '📚' })
    expect(categorieenMap.get('erotiek')).toEqual({ id: 'erotiek', naam: 'Erotiek', icoon: '🔞' })
  })
})

describe('ZoekvraagUi', () => {
  it('definieert de juiste typen voor zoekopdrachten', () => {
    const zoekvraag: ZoekvraagUi = {
      tekst: 'Test zoekopdracht',
      veld: 'titel',
      categorie: 'beeld',
      subfilters: ['subfilter1', 'subfilter2'],
      bewaard: true,
      sorteer: 'datum',
      oplopend: true,
    }

    expect(zoekvraag).toEqual({
      tekst: 'Test zoekopdracht',
      veld: 'titel',
      categorie: 'beeld',
      subfilters: ['subfilter1', 'subfilter2'],
      bewaard: true,
      sorteer: 'datum',
      oplopend: true,
    })
  })

  it('accepteert optionele velden', () => {
    const minimaleZoekvraag: ZoekvraagUi = {}

    expect(minimaleZoekvraag).toEqual({})
  })
})
