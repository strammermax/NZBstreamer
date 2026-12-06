// API-laag: schermen gebruiken alleen `api`. Nu nepdata (nep.ts); straks de server (zelfde typen).
import * as nep from './nep'

export class ApiFout extends Error {
  readonly status: number
  constructor(status: number, bericht: string) {
    super(bericht)
    this.status = status
  }
}

export async function haal<T>(pad: string, init?: RequestInit): Promise<T> {
  const antwoord = await fetch(pad, { headers: { Accept: 'application/json' }, ...init })
  if (!antwoord.ok) throw new ApiFout(antwoord.status, `${pad}: ${antwoord.status} ${antwoord.statusText}`)
  return (await antwoord.json()) as T
}

export interface Gezondheid { status: string; versie: string }

export const api = {
  gezondheid: () => haal<Gezondheid>('/api/health'),
  films: nep.films,
  aantallen: nep.aantallen,
  film: nep.film,
  streamStatus: nep.streamStatus,
  plaatsReactie: nep.plaatsReactie,
  naarSab: nep.naarSab,
  blokkeer: nep.blokkeer,
  isGeblokkeerd: nep.isGeblokkeerd,
  nzbUrl: (id: string, bestand?: string) => `/api/nzb/${encodeURIComponent(id)}${bestand ? `?bestand=${encodeURIComponent(bestand)}` : ''}`,
  streamUrl: (releaseId: string) => `/api/stream/${encodeURIComponent(releaseId)}`,
}
