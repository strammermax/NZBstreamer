import Sortable from 'sortablejs'

type Sortering = { sortable: Sortable; verwijzingen: number; opslag: string }
const sorteringen = new WeakMap<HTMLElement, Sortering>()

function paneelKinderen(container: HTMLElement): HTMLElement[] {
  return [...container.children].filter((kind): kind is HTMLElement =>
    kind instanceof HTMLElement && kind.querySelectorAll('.panel.panel-icon').length === 1,
  )
}

function paneelId(paneel: HTMLElement, volgnummer: number): string {
  const bestaand = paneel.dataset.paneelVolgordeId
  if (bestaand) return bestaand
  const titel = paneel.querySelector<HTMLElement>('.panel-hdr')?.textContent?.trim() || 'paneel'
  const basis = titel.toLocaleLowerCase('nl-NL').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'paneel'
  const id = `${basis}-${volgnummer + 1}`
  paneel.dataset.paneelVolgordeId = id
  return id
}

function opslagPad(container: HTMLElement): string {
  const delen: string[] = []
  let huidig: HTMLElement | null = container
  while (huidig && huidig !== document.body && !huidig.classList.contains('app-content')) {
    const broers = huidig.parentElement ? [...huidig.parentElement.children].filter(e => e.tagName === huidig!.tagName) : []
    const index = broers.indexOf(huidig)
    const type = huidig.id ? `#${huidig.id}` : `${huidig.tagName.toLowerCase()}.${[...huidig.classList].slice(0, 2).join('.')}:${index}`
    delen.unshift(type)
    huidig = huidig.parentElement
  }
  return `nzbstreamer.panelvolgorde:${location.pathname}:${delen.join('/')}`
}

export function pasPaneelVolgordeToe(container: HTMLElement, sleutel: string): void {
  let opgeslagen: unknown
  try { opgeslagen = JSON.parse(localStorage.getItem(sleutel) ?? 'null') } catch { return }
  if (!Array.isArray(opgeslagen) || !opgeslagen.every(id => typeof id === 'string')) return
  const kinderen = paneelKinderen(container)
  const panelen = kinderen.map(kind => kind.querySelector<HTMLElement>('.panel.panel-icon')!)
  const ids = new Map(panelen.map((paneel, index) => [paneelId(paneel, index), paneel]))
  const gerangschikt = opgeslagen.map(id => ids.get(id)).filter((paneel): paneel is HTMLElement => Boolean(paneel))
  for (const paneel of panelen) if (!gerangschikt.includes(paneel)) gerangschikt.push(paneel)
  const gesorteerdeKinderen = gerangschikt.map(paneel => paneel.parentElement!).filter(kind => kinderen.includes(kind))
  if (gesorteerdeKinderen.length !== kinderen.length) return
  const tijdelijkePlekken = kinderen.map(() => document.createComment('paneel-volgorde'))
  kinderen.forEach((kind, index) => container.replaceChild(tijdelijkePlekken[index], kind))
  gesorteerdeKinderen.forEach((kind, index) => container.replaceChild(kind, tijdelijkePlekken[index]))
}

function vindContainer(paneel: HTMLElement): HTMLElement | null {
  if (paneel.closest('.verplaatsbaar')) return null
  let huidig = paneel.parentElement
  while (huidig && huidig !== document.body && !huidig.classList.contains('app-content')) {
    const kinderen = paneelKinderen(huidig)
    if (kinderen.length > 1 && kinderen.some(kind => kind.contains(paneel))) return huidig
    huidig = huidig.parentElement
  }
  return null
}

function bereidKinderenVoor(container: HTMLElement): string[] {
  const kinderen = paneelKinderen(container)
  const telling = new Map<string, number>()
  return kinderen.map((kind, index) => {
    kind.dataset.paneelSortItem = ''
    const paneel = kind.querySelector<HTMLElement>('.panel.panel-icon')!
    const basis = (paneel.querySelector<HTMLElement>('.panel-hdr')?.textContent?.trim() || 'paneel')
      .toLocaleLowerCase('nl-NL').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || `paneel-${index + 1}`
    const aantal = (telling.get(basis) ?? 0) + 1
    telling.set(basis, aantal)
    const id = paneelId(paneel, aantal - 1)
    kind.dataset.paneelSortId = id
    return id
  })
}

export function registreerPaneel(paneel: HTMLElement): () => void {
  const container = vindContainer(paneel)
  if (!container) return () => {}
  bereidKinderenVoor(container)
  const sleutel = opslagPad(container)
  const bestaand = sorteringen.get(container)
  if (bestaand) bestaand.verwijzingen++
  else {
    container.classList.add('paneel-sort-container')
    pasPaneelVolgordeToe(container, sleutel)
    const sortable = Sortable.create(container, {
      draggable: '[data-paneel-sort-item]',
      handle: '.panel-hdr, .sleepgreep',
      filter: 'button, a, input, select, textarea',
      preventOnFilter: false,
      animation: 150,
      onEnd: () => {
        const volgorde = paneelKinderen(container).map(kind => kind.dataset.paneelSortId).filter((id): id is string => Boolean(id))
        try { localStorage.setItem(sleutel, JSON.stringify(volgorde)) } catch { /* lokale opslag kan uitstaan */ }
      },
    })
    sorteringen.set(container, { sortable, verwijzingen: 1, opslag: sleutel })
  }
  return () => {
    const registratie = sorteringen.get(container)
    if (!registratie) return
    registratie.verwijzingen--
    if (registratie.verwijzingen > 0) return
    registratie.sortable.destroy()
    container.classList.remove('paneel-sort-container')
    for (const kind of paneelKinderen(container)) delete kind.dataset.paneelSortItem
    sorteringen.delete(container)
  }
}
