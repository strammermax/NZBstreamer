// Externe videospelers die vanuit de webspeler te openen zijn; welke zichtbaar zijn kies je per apparaat.
export type Systeem = 'windows' | 'mac' | 'linux' | 'android' | 'ios'

export function systeem(agent = navigator.userAgent): Systeem {
  if (/Android/.test(agent)) return 'android'
  // Een iPad doet zich voor als Mac, maar heeft een aanraakscherm.
  if (/iPhone|iPad/.test(agent) || (/Macintosh/.test(agent) && navigator.maxTouchPoints > 1)) return 'ios'
  return /Windows/.test(agent) ? 'windows' : /Mac/.test(agent) ? 'mac' : 'linux'
}

export type ExterneSpeler = {
  id: string
  naam: string
  voor: Systeem[]
  standaard: boolean
  uitleg: string
  // Het adres om de app mee te openen; null = een afspeellijst (.m3u) downloaden.
  link: (adres: string, op: Systeem) => string | null
}

const SPELERS: ExterneSpeler[] = [
  {
    id: 'vlc', naam: 'VLC', voor: ['windows', 'mac', 'linux', 'android', 'ios'], standaard: true,
    uitleg: 'Op een computer wordt een .m3u-bestand gedownload dat je met VLC opent; op telefoon en tablet opent de app direct.',
    link: (adres, op) => op === 'ios' ? `vlc-x-callback://x-callback-url/stream?url=${encodeURIComponent(adres)}` : op === 'android' ? `vlc://${adres}` : null,
  },
  { id: 'potplayer', naam: 'PotPlayer', voor: ['windows'], standaard: true, uitleg: 'PotPlayer moet op deze computer geïnstalleerd zijn.', link: adres => `potplayer://${adres}` },
  { id: 'iina', naam: 'IINA', voor: ['mac'], standaard: false, uitleg: 'Gratis speler voor de Mac.', link: adres => `iina://weblink?url=${encodeURIComponent(adres)}` },
  { id: 'infuse', naam: 'Infuse', voor: ['mac', 'ios'], standaard: false, uitleg: 'Speler voor Mac, iPhone en iPad.', link: adres => `infuse://x-callback-url/play?url=${encodeURIComponent(adres)}` },
  {
    id: 'mxplayer', naam: 'MX Player', voor: ['android'], standaard: false, uitleg: 'Speler voor Android.',
    link: adres => { const u = new URL(adres); return `intent://${u.host}${u.pathname}${u.search}#Intent;scheme=${u.protocol.slice(0, -1)};package=com.mxtech.videoplayer.ad;type=video/*;end` },
  },
  { id: 'm3u', naam: 'Andere speler (.m3u)', voor: ['windows', 'mac', 'linux'], standaard: false, uitleg: 'Voor mpv, MPC-HC, SMPlayer en andere: het bestand opent in de speler die je computer voor .m3u gebruikt.', link: () => null },
]

const SLEUTEL = 'nzbstreamer.externeSpelers'
const leesKeuzes = (): Record<string, boolean> => {
  try { const waarde: unknown = JSON.parse(localStorage.getItem(SLEUTEL) ?? '{}'); return waarde && typeof waarde === 'object' ? waarde as Record<string, boolean> : {} }
  catch { return {} }
}

export const SYSTEMEN: [Systeem, string][] = [['windows', 'Windows'], ['mac', 'Mac'], ['linux', 'Linux'], ['android', 'Android'], ['ios', 'iPhone/iPad']]

/** Alle spelers, met of ze op dit apparaat kunnen werken en of ze zichtbaar moeten zijn. */
export function leesExterneSpelers(op = systeem()) {
  const keuzes = leesKeuzes()
  return SPELERS.map(s => ({ ...s, hier: s.voor.includes(op), aan: keuzes[s.id] ?? s.standaard }))
}

export function bewaarExterneSpeler(id: string, aan: boolean) {
  try { localStorage.setItem(SLEUTEL, JSON.stringify({ ...leesKeuzes(), [id]: aan })) } catch { /* opslag geblokkeerd: dan alleen nu */ }
}
