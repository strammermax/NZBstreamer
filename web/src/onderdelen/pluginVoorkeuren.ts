import { useQuery } from '@tanstack/react-query'
import { haal } from '@/api/client'
import type { PluginGebruikersVoorkeuren } from '@/api/typen'
import { useAanmelding } from './aanmelding'

export const usePluginVoorkeuren = (pluginId: string) => {
  const aanmelding = useAanmelding().data
  return useQuery({
    queryKey: ['mijn-pluginvoorkeur', pluginId],
    queryFn: () => haal<PluginGebruikersVoorkeuren>(`/api/ik/plugins/${encodeURIComponent(pluginId)}/voorkeuren`),
    enabled: aanmelding?.accountsAan === true && aanmelding.aangemeld,
    retry: false,
    staleTime: 30_000,
  })
}
