const SLEUTEL = 'nzbstreamer-favoriete-spotters'

export function leesFavorieteSpotters(): string[] {
  try {
    const raw = localStorage.getItem(SLEUTEL)
    const waarde: unknown = raw ? JSON.parse(raw) : []
    if (!Array.isArray(waarde)) return []
    return [...new Set(waarde.filter((id): id is string => typeof id === 'string' && /^[a-zA-Z0-9_-]{1,64}$/.test(id)))].slice(0, 100)
  } catch {
    return []
  }
}

export function wisselFavorieteSpotter(huidig: string[], id: string): string[] {
  if (!/^[a-zA-Z0-9_-]{1,64}$/.test(id)) return huidig
  return huidig.includes(id) ? huidig.filter((x) => x !== id) : huidig.length < 100 ? [...huidig, id] : huidig
}

export function schrijfFavorieteSpotters(ids: string[]): void {
  try { localStorage.setItem(SLEUTEL, JSON.stringify(ids.slice(0, 100))) } catch { /* opslag kan door browserinstellingen zijn geblokkeerd */ }
}
