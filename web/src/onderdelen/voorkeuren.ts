// Client-voorkeuren in localStorage: watchlist en favoriete afzenders.
import { useSyncExternalStore } from 'react'

const luisteraars = new Set<() => void>()
const lees = (k: string): string[] => { try { return JSON.parse(localStorage.getItem(k) ?? '[]') } catch { return [] } }
const cache = new Map<string, string[]>()
function haal(k: string) { if (!cache.has(k)) cache.set(k, lees(k)); return cache.get(k)! }
export function wissel(k: 'watchlist' | 'favorieten', waarde: string) {
  const oud = haal(k)
  const nieuw = oud.includes(waarde) ? oud.filter(x => x !== waarde) : [...oud, waarde]
  cache.set(k, nieuw); localStorage.setItem(k, JSON.stringify(nieuw)); luisteraars.forEach(f => f())
}
export function useLijst(k: 'watchlist' | 'favorieten') {
  return useSyncExternalStore(f => { luisteraars.add(f); return () => { luisteraars.delete(f) } }, () => haal(k))
}

export type OndertitelTaal = 'nl' | 'en' | 'uit'
export interface OndertitelVoorkeur { aan: boolean; taal: OndertitelTaal }
const sleutelOndertitel = 'nzbstreamer.speler.ondertitels'
const standaardOndertitel: OndertitelVoorkeur = { aan: true, taal: 'nl' }

export function leesOndertitelVoorkeur(): OndertitelVoorkeur {
  try {
    const waarde = JSON.parse(localStorage.getItem(sleutelOndertitel) ?? 'null') as Partial<OndertitelVoorkeur> | null
    if (!waarde || typeof waarde.aan !== 'boolean' || !['nl', 'en', 'uit'].includes(waarde.taal ?? '')) return standaardOndertitel
    return { aan: waarde.aan, taal: waarde.taal! }
  } catch { return standaardOndertitel }
}

export function bewaarOndertitelVoorkeur(waarde: OndertitelVoorkeur) {
  localStorage.setItem(sleutelOndertitel, JSON.stringify(waarde))
}
