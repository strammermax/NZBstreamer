import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { MouseEvent } from 'react'
import { api } from '../api/client'

const queryKey = ['spots-bewaard'] as const

export function BewaardeSter({ messageId, className }: { messageId: string; className?: string }) {
  const cache = useQueryClient()
  const lijst = useQuery({ queryKey, queryFn: api.spotsBewaard, retry: false })
  const bewaren = lijst.data?.includes(messageId) ?? false
  const wijzig = useMutation({
    mutationFn: () => api.spotBewaren(messageId, !bewaren),
    onMutate: async () => {
      await cache.cancelQueries({ queryKey })
      const oud = cache.getQueryData<string[]>(queryKey) ?? []
      cache.setQueryData<string[]>(queryKey, bewaren ? oud.filter(id => id !== messageId) : [messageId, ...oud])
      return { oud }
    },
    onError: (_error, _variabelen, context) => { if (context) cache.setQueryData(queryKey, context.oud) },
    onSettled: () => cache.invalidateQueries({ queryKey }),
  })
  const click = (event: MouseEvent<HTMLButtonElement>) => { event.stopPropagation(); wijzig.mutate() }
  return <>
    <button type="button" className={className} aria-label={bewaren ? 'Van watchlist verwijderen' : 'Aan watchlist toevoegen'} aria-pressed={bewaren} title={bewaren ? 'Verwijderen uit bewaard' : 'Spot bewaren'} disabled={lijst.isPending || lijst.isError || wijzig.isPending} onClick={click} onKeyDown={event => event.stopPropagation()}>{bewaren ? '★' : '☆'}</button>
    {lijst.isError && <span role="alert">Watchlist kon niet worden geladen.</span>}
    {wijzig.isError && <span role="alert">{wijzig.error instanceof Error ? wijzig.error.message : 'Bewaarde spots opslaan is mislukt.'}</span>}
  </>
}
