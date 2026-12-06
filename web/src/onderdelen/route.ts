// Minimale hash-router (geen extra pakket): #/  #/detail/<id>  #/afspelen/<releaseId>  #/instellingen
import { useSyncExternalStore } from 'react'

export type Route = { scherm: 'posters'; poster?: string } | { scherm: 'instellingen' } | { scherm: 'plugins' } | { scherm: 'bibliotheek' } | { scherm: 'detail'; id: string; groep?: string; versies?: number; melding?: string } | { scherm: 'speler'; releaseId: string; los?: boolean } | { scherm: 'nzb'; id: string }

export function leesRoute(hash: string, pathname = ''): Route {
  const solo = pathname.match(/^\/speler\/([^/]+)\/?$/)
  if (solo) return { scherm: 'speler', releaseId: decodeURIComponent(solo[1]), los: true }
  const [pad, zoek = ''] = hash.replace(/^#/, '').split('?')
  const [, a, b] = pad.split('/')
  if (!a) {
    const poster = new URLSearchParams(zoek).get('poster')
    return { scherm: 'posters', ...(poster ? { poster } : {}) }
  }
  if (a === 'instellingen' && !b) return { scherm: 'instellingen' }
  if (a === 'plugins' && !b) return { scherm: 'plugins' }
  if (a === 'bibliotheek' && !b) return { scherm: 'bibliotheek' }
  if ((a === 'detail' || a === 'film') && b) {
    const params = new URLSearchParams(zoek)
    const aantal = Number(params.get('versies'))
    return { scherm: 'detail', id: decodeURIComponent(b), ...(params.has('groep') ? { groep: params.get('groep')! } : {}), ...(Number.isInteger(aantal) && aantal > 0 ? { versies: aantal } : {}), ...(params.has('melding') ? { melding: params.get('melding')! } : {}) }
  }
  if (a === 'afspelen' && b) return { scherm: 'speler', releaseId: decodeURIComponent(b) }
  if (a === 'nzb' && b) return { scherm: 'nzb', id: decodeURIComponent(b) }
  return { scherm: 'posters' }
}

export const ga = (pad: string) => { window.location.hash = pad }

const abonneer = (f: () => void) => { window.addEventListener('hashchange', f); return () => window.removeEventListener('hashchange', f) }
export function useRoute(): Route {
  const route = useSyncExternalStore(abonneer, () => `${window.location.pathname}|${window.location.hash}`)
  const [pathname, hash = ''] = route.split('|')
  return leesRoute(hash, pathname)
}
