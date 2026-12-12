import { useQuery } from '@tanstack/react-query'
import { haal } from '@/api/client'
import type { Spot } from '@/api/typen'

export const useRecenteSpots = () => useQuery({
  queryKey: ['browser-meldingen-spots'],
  queryFn: ({ signal }) => haal<{ spots: Spot[] }>('/api/spots?pagina=1&perPagina=20&sorteer=datum&oplopend=false', { signal }),
  refetchInterval: 30_000,
  retry: false,
})
