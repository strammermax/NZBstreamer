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
