export type BrowserMeldingInstellingen = { nieuweSpots: boolean; wensen: boolean }
const SLEUTEL = 'nzbstreamer.browsermeldingen'

export function leesBrowserMeldingInstellingen(): BrowserMeldingInstellingen {
  try {
    const raw = localStorage.getItem(SLEUTEL)
    const data: unknown = raw ? JSON.parse(raw) : null
    if (typeof data !== 'object' || data === null) return { nieuweSpots: false, wensen: false }
    const waarden = data as Partial<BrowserMeldingInstellingen>
    return { nieuweSpots: waarden.nieuweSpots === true, wensen: waarden.wensen === true }
  } catch { return { nieuweSpots: false, wensen: false } }
}

export function schrijfBrowserMeldingInstellingen(waarden: BrowserMeldingInstellingen): void {
  try { localStorage.setItem(SLEUTEL, JSON.stringify(waarden)) } catch { /* browseropslag kan zijn uitgeschakeld */ }
}

export function browserMeldingMogelijk(): boolean {
  return window.isSecureContext !== false && typeof Notification !== 'undefined'
}

export async function vraagBrowserMeldingToestemming(): Promise<boolean> {
  if (!browserMeldingMogelijk()) return false
  if (Notification.permission === 'granted') return true
  if (Notification.permission !== 'default') return false
  try { return await Notification.requestPermission() === 'granted' } catch { return false }
}

export function toonBrowserMelding(titel: string, tekst: string, link?: string | null): boolean {
  if (!browserMeldingMogelijk() || Notification.permission !== 'granted') return false
  const melding = new Notification(titel, { body: tekst, tag: `nzbstreamer-${titel}` })
  if (link) melding.onclick = () => { window.focus(); window.location.hash = `#${link}`; melding.close() }
  return true
}

export function nieuweSpotIds(ids: string[], eerder: Set<string>): string[] { return ids.filter(id => !eerder.has(id)) }
