// Minimale hash-router (geen extra pakket): #/  #/detail/<id>  #/afspelen/<releaseId>  #/instellingen
import { useSyncExternalStore } from 'react'

export interface SpelerContext { titel?: string; jaar?: number; tmdb?: number; imdb?: string; tvdb?: number; seizoen?: number; aflevering?: number }
export type Route = { scherm: 'posters'; poster?: string } | { scherm: 'status' } | { scherm: 'instellingen' } | { scherm: 'plugins'; id?: string } | { scherm: 'bibliotheek' } | { scherm: 'downloads' } | { scherm: 'detail'; id: string; groep?: string; versies?: number; melding?: string } | { scherm: 'speler'; releaseId: string; los?: boolean; context?: SpelerContext; bestand?: string } | { scherm: 'nzb'; id: string }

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
  if (a === 'status' && !b) return { scherm: 'status' }
  if (a === 'plugins') return { scherm: 'plugins', ...(b ? { id: decodeURIComponent(b) } : {}) }
  if (a === 'bibliotheek' && !b) return { scherm: 'bibliotheek' }
  if (a === 'downloads' && !b) return { scherm: 'downloads' }
  if ((a === 'detail' || a === 'film') && b) {
    const params = new URLSearchParams(zoek)
    const aantal = Number(params.get('versies'))
    return { scherm: 'detail', id: decodeURIComponent(b), ...(params.has('groep') ? { groep: params.get('groep')! } : {}), ...(Number.isInteger(aantal) && aantal > 0 ? { versies: aantal } : {}), ...(params.has('melding') ? { melding: params.get('melding')! } : {}) }
  }
  if (a === 'afspelen' && b) {
    const params = new URLSearchParams(zoek)
    const jaar = Number(params.get('jaar')), tmdb = Number(params.get('tmdb')), tvdb = Number(params.get('tvdb')), seizoen = Number(params.get('seizoen')), aflevering = Number(params.get('aflevering'))
    const context: SpelerContext = {
      ...(params.has('titel') ? { titel: params.get('titel')! } : {}),
      ...(Number.isInteger(jaar) && jaar > 0 ? { jaar } : {}),
      ...(Number.isInteger(tmdb) && tmdb > 0 ? { tmdb } : {}),
      ...(params.has('imdb') ? { imdb: params.get('imdb')! } : {}),
      ...(Number.isInteger(tvdb) && tvdb > 0 ? { tvdb } : {}),
      ...(Number.isInteger(seizoen) && seizoen > 0 ? { seizoen } : {}),
      ...(Number.isInteger(aflevering) && aflevering > 0 ? { aflevering } : {}),
    }
    return { scherm: 'speler', releaseId: decodeURIComponent(b), ...(Object.keys(context).length ? { context } : {}), ...(params.has('bestand') ? { bestand: params.get('bestand')! } : {}) }
  }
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
