// Minimale hash-router (geen extra pakket): #/  #/detail/<id>  #/afspelen/<releaseId>  #/instellingen
import { useSyncExternalStore } from 'react'

export type Route = { scherm: 'posters' } | { scherm: 'instellingen' } | { scherm: 'plugins' } | { scherm: 'detail'; id: string } | { scherm: 'speler'; releaseId: string } | { scherm: 'nzb'; id: string }

export function leesRoute(hash: string): Route {
  const [, a, b] = hash.replace(/^#/, '').split('/')
  if (a === 'instellingen' && !b) return { scherm: 'instellingen' }
  if (a === 'plugins' && !b) return { scherm: 'plugins' }
  if ((a === 'detail' || a === 'film') && b) return { scherm: 'detail', id: decodeURIComponent(b) }
  if (a === 'afspelen' && b) return { scherm: 'speler', releaseId: decodeURIComponent(b) }
  if (a === 'nzb' && b) return { scherm: 'nzb', id: decodeURIComponent(b) }
  return { scherm: 'posters' }
}

export const ga = (pad: string) => { window.location.hash = pad }

const abonneer = (f: () => void) => { window.addEventListener('hashchange', f); return () => window.removeEventListener('hashchange', f) }
export function useRoute(): Route {
  const hash = useSyncExternalStore(abonneer, () => window.location.hash)
  return leesRoute(hash)
}
