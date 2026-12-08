// Knoppen die draaiende plugins aanbieden, en of de ingebouwde SABnzbd-knoppen nog nodig zijn.
import { useQuery } from '@tanstack/react-query'
import { api, haal } from '@/api/client'
import { toast } from 'react-toastify'
import { waarschuw } from '@/views/spots/waarschuw'

export type PluginActie = { plugin: string; id: string; label: string; icoon: string | null; bij: 'spot' | 'nzb'; categorieen: number[] | null; rol: string }

export const usePluginActies = (bij: 'spot' | 'nzb', categorie?: number) => {
  const q = useQuery({ queryKey: ['plugin-acties'], queryFn: () => haal<PluginActie[]>('/api/plugins/acties'), staleTime: 30_000, retry: false })
  return (q.data ?? []).filter((a) => a.bij === bij && (categorie === undefined || !a.categorieen?.length || a.categorieen.includes(categorie)))
}

// De ingebouwde knoppen vervallen als de SABnzbd-plugin draait, anders staan ze er dubbel.
export const useSabIngebouwd = () => {
  const instellingen = useQuery({ queryKey: ['instellingen', 'sabnzbd'], queryFn: api.sabnzbdInstellingen, retry: false })
  const plugin = [...usePluginActies('spot'), ...usePluginActies('nzb')].some((a) => a.plugin === 'sabnzbd')
  return Boolean(instellingen.data?.aan && instellingen.data.sleutelIngesteld && !plugin)
}

export const voerActieUit = async (actie: PluginActie, doel: { messageId?: string; nzbId?: string }) => {
  try {
    const antwoord = await fetch(`/api/plugins/acties/${encodeURIComponent(actie.plugin)}/${encodeURIComponent(actie.id)}`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(doel) })
    const gegevens = (await antwoord.json().catch(() => null)) as { melding?: string } | null
    const tekst = gegevens?.melding ?? (antwoord.ok ? 'Uitgevoerd.' : `Mislukt (${antwoord.status}).`)
    if (antwoord.ok) toast.success(`${actie.label}: ${tekst}`)
    else waarschuw(actie.label, tekst)
  } catch (e) {
    waarschuw(actie.label, (e as Error).message)
  }
}
