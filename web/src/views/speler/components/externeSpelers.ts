// Externe videospelers die vanuit de webspeler te openen zijn. Welke je wilt zien hoort bij je account (zonder
// accounts: bij dit apparaat); wat hier niet werkt wordt standaard vanzelf verborgen.
import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { haal } from '../../../api/client'
import { useAanmelding } from '../../../onderdelen/aanmelding'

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

export const SYSTEMEN: [Systeem, string][] = [['windows', 'Windows'], ['mac', 'Mac'], ['linux', 'Linux'], ['android', 'Android'], ['ios', 'iPhone/iPad']]

export type SpelerKeuze = { keuzes: Record<string, boolean>; autoVerberg: boolean }

function alsKeuze(waarde: unknown): SpelerKeuze | null {
  if (!waarde || typeof waarde !== 'object') return null
  const w = waarde as Partial<SpelerKeuze>
  // Eerdere opslag was alleen de lijst met keuzes.
  return w.keuzes ? { keuzes: w.keuzes, autoVerberg: w.autoVerberg !== false } : { keuzes: waarde as Record<string, boolean>, autoVerberg: true }
}

const SLEUTEL = 'nzbstreamer.externeSpelers'
function leesLokaal(): SpelerKeuze {
  try { return alsKeuze(JSON.parse(localStorage.getItem(SLEUTEL) ?? '{}')) ?? { keuzes: {}, autoVerberg: true } }
  catch { return { keuzes: {}, autoVerberg: true } }
}

type Voorkeuren = { weergave: Record<string, unknown>; release: unknown }
const voorkeuren = () => haal<Voorkeuren>('/api/ik/instellingen')

/** De keuze van deze gebruiker en een functie om hem te wijzigen. */
export function useSpelerKeuze() {
  const accounts = Boolean(useAanmelding().data?.accountsAan)
  const cache = useQueryClient()
  const server = useQuery({ queryKey: ['spelerkeuze'], queryFn: async () => alsKeuze((await voorkeuren()).weergave?.externeSpelers), enabled: accounts, retry: false })
  const [lokaal, zetLokaal] = useState(leesLokaal)
  const keuze = (accounts && server.data) || lokaal
  const bewaren = useMutation({
    // Na elkaar, zodat snel schakelen niet door elkaar loopt.
    scope: { id: 'spelerkeuze' },
    mutationFn: async (nieuw: SpelerKeuze) => {
      const nu = await voorkeuren()
      const r = await fetch('/api/ik/instellingen', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ weergave: { ...nu.weergave, externeSpelers: nieuw }, release: nu.release }) })
      if (!r.ok) throw new Error('De keuze is niet bij je account opgeslagen.')
    },
  })
  const zet = (nieuw: SpelerKeuze) => {
    zetLokaal(nieuw)
    try { localStorage.setItem(SLEUTEL, JSON.stringify(nieuw)) } catch { /* opslag geblokkeerd: dan alleen nu */ }
    if (accounts) { cache.setQueryData(['spelerkeuze'], nieuw); bewaren.mutate(nieuw) }
  }
  return { keuze, zet, fout: bewaren.isError ? bewaren.error.message : '' }
}

/** Alle spelers, met of ze op dit apparaat werken, aan staan en in de videospeler zichtbaar zijn. */
export function externeSpelers(keuze: SpelerKeuze, op = systeem()) {
  return SPELERS.map(s => {
    const hier = s.voor.includes(op)
    const aan = keuze.keuzes[s.id] ?? s.standaard
    return { ...s, hier, aan, zichtbaar: aan && (hier || !keuze.autoVerberg) }
  })
}
