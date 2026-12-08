export type VensterMaten = { speler: number; lezer: number }
const SLEUTEL = 'nzbstreamer.venster-maten'
const geldig = (maat: unknown): maat is number => typeof maat === 'number' && Number.isInteger(maat) && maat >= 50 && maat <= 100 && maat % 5 === 0

export function leesVensterMaten(): VensterMaten {
  try {
    const data: unknown = JSON.parse(localStorage.getItem(SLEUTEL) ?? '{}')
    if (typeof data !== 'object' || data === null) return { speler: 100, lezer: 100 }
    const maten = data as Partial<VensterMaten>
    return { speler: geldig(maten.speler) ? maten.speler : 100, lezer: geldig(maten.lezer) ? maten.lezer : 100 }
  } catch { return { speler: 100, lezer: 100 } }
}

export function bewaarVensterMaten(maten: VensterMaten): void {
  try { localStorage.setItem(SLEUTEL, JSON.stringify(maten)) } catch { /* browseropslag kan zijn uitgeschakeld */ }
}
