// Meldingen van de server (opdracht 051; vormen in docs/opdrachten/051-api-vormen.md).
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { haal } from '@/api/client'

export type Melding = { id: number; soort: string; ernst: 'info' | 'gelukt' | 'waarschuwing' | 'fout'; titel: string; tekst: string; link: string | null; poster: string | null; tijd: string; gelezen: boolean }
export type MeldingenLijst = { meldingen: Melding[]; ongelezen: number; perSoort: Record<string, number>; totaal: number; pagina: number; perPagina: number }

export const SOORTEN: Record<string, string> = { download: 'Downloads', watchlist: 'Watchlist', wens: 'Wensenlijst', server: 'Server', update: 'Updates' }
export const ERNST: Record<Melding['ernst'], string> = { info: 'info', gelukt: 'success', waarschuwing: 'warning', fout: 'danger' }

export const useMeldingen = (vraag: string) =>
  useQuery({ queryKey: ['meldingen', vraag], queryFn: () => haal<MeldingenLijst>(`/api/meldingen?${vraag}`), refetchInterval: 30_000, retry: false })

export const useMeldingActies = () => {
  const cache = useQueryClient()
  const doe = async (pad: string, method: string, body?: unknown) => {
    await haal<void>(pad, { method, headers: { 'Content-Type': 'application/json' }, body: body ? JSON.stringify(body) : undefined })
    await cache.invalidateQueries({ queryKey: ['meldingen'] })
  }
  return {
    markeer: (ids: number[], gelezen = true) => doe('/api/meldingen/gelezen', 'PUT', { ids, gelezen }),
    allesGelezen: () => doe('/api/meldingen/gelezen/alles', 'PUT'),
    verwijder: (id: number) => doe(`/api/meldingen/${id}`, 'DELETE'),
    wisGelezen: () => doe('/api/meldingen/gelezen', 'DELETE'),
  }
}
