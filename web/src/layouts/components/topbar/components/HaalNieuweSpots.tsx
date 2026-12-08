import { useMutation, useQueryClient } from '@tanstack/react-query'
import { api } from '@/api/client'
import { basePath } from '@/helpers'

const HaalNieuweSpots = () => {
  const cache = useQueryClient()
  const synchroniseren = useMutation({
    mutationFn: api.spotsSyncStart,
    onSuccess: async () => {
      await Promise.all([
        cache.invalidateQueries({ queryKey: ['spots'] }),
        cache.invalidateQueries({ queryKey: ['dashboard-spots'] }),
        cache.invalidateQueries({ queryKey: ['browser-meldingen-spots'] }),
      ])
    },
  })

  return (
    <button
      type="button"
      className="btn btn-system"
      aria-label="Verversen & Nieuwe spots ophalen"
      title={synchroniseren.isError ? 'Synchroniseren is niet gestart' : 'Verversen & Nieuwe spots ophalen'}
      disabled={synchroniseren.isPending}
      onClick={() => synchroniseren.mutate()}>
      <svg className={`sa-icon sa-icon-2x${synchroniseren.isPending ? ' icoon-draait' : ''}`} aria-hidden="true">
        <use href={`${basePath}/icons/sprite.svg#refresh-ccw`} />
      </svg>
      <span className="visually-hidden" role="status" aria-live="polite">
        {synchroniseren.isPending ? 'Spots verversen…' : synchroniseren.isError ? 'Spots synchroniseren is niet gelukt.' : ''}
      </span>
    </button>
  )
}

export default HaalNieuweSpots
