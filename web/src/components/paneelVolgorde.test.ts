import { describe, expect, it, vi } from 'vitest'
import { pasPaneelVolgordeToe } from './paneelVolgorde'

describe('paneelvolgorde', () => {
  it('herstelt alleen de opgeslagen volgorde van panelen op hetzelfde scherm', () => {
    const opslag = new Map<string, string>([['volgorde', JSON.stringify(['tweede-1', 'eerste-1'])]])
    vi.stubGlobal('localStorage', {
      getItem: (sleutel: string) => opslag.get(sleutel) ?? null,
      setItem: (sleutel: string, waarde: string) => opslag.set(sleutel, waarde),
    } as unknown as Storage)
    const container = document.createElement('div')
    const maakPaneel = (id: string, titel: string) => {
      const wrapper = document.createElement('div')
      const paneel = document.createElement('div')
      paneel.className = 'panel panel-icon'
      paneel.dataset.paneelVolgordeId = id
      paneel.innerHTML = `<div class="panel-hdr"><h2>${titel}</h2></div>`
      wrapper.appendChild(paneel)
      return wrapper
    }
    container.append(maakPaneel('eerste-1', 'Eerste'), maakPaneel('tweede-1', 'Tweede'), maakPaneel('derde-1', 'Derde'))

    pasPaneelVolgordeToe(container, 'volgorde')

    expect([...container.children].map(element => element.querySelector('h2')?.textContent)).toEqual(['Tweede', 'Eerste', 'Derde'])
  })
})
