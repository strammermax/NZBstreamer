// Gemaakt door de PC (lokaal model devstral:24b); nog te controleren door Claude of Codex.
import { describe, expect, it } from 'vitest'
import { alleenBestand } from './nzbBestand'

describe('nzbBestand', () => {
  it('maakt een NZB met alleen het gekozen bestand', () => {
    const xml = `
      <nzb>
        <file subject="Test bestand 1" />
        <file subject="Test bestand 2" />
        <file subject="Test bestand 3" />
      </nzb>
    `
    const result = alleenBestand(xml, 'Test bestand 2')
    const doc = new DOMParser().parseFromString(result, 'application/xml')
    const bestanden = [...doc.documentElement.children].filter((e) => e.localName === 'file')
    expect(bestanden.length).toBe(1)
    expect(bestanden[0].getAttribute('subject')).toBe('Test bestand 2')
  })

  it('gooit een fout als het bestand niet eenduidig is', () => {
    const xml = `
      <nzb>
        <file subject="Test bestand" />
        <file subject="Test bestand" />
      </nzb>
    `
    expect(() => alleenBestand(xml, 'Test bestand')).toThrow('Dit bestand is niet eenduidig in de NZB te vinden.')
  })

  it('gooit een fout als het bestand niet gevonden kan worden', () => {
    const xml = `
      <nzb>
        <file subject="Test bestand 1" />
        <file subject="Test bestand 2" />
      </nzb>
    `
    expect(() => alleenBestand(xml, 'Niet bestaand bestand')).toThrow('Dit bestand is niet eenduidig in de NZB te vinden.')
  })

  it('werkt met een onderwerp dat een naam bevat', () => {
    const xml = `
      <nzb>
        <file subject="Test bestand 1" />
        <file subject="Test bestand 2" />
        <file subject="Test bestand 3" />
      </nzb>
    `
    const result = alleenBestand(xml, 'Test bestand 2')
    const doc = new DOMParser().parseFromString(result, 'application/xml')
    const bestanden = [...doc.documentElement.children].filter((e) => e.localName === 'file')
    expect(bestanden.length).toBe(1)
    expect(bestanden[0].getAttribute('subject')).toBe('Test bestand 2')
  })
})
