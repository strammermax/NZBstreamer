// Afspelen: schermvullend, vanuit de app (/afspelen/:id) of in een eigen venster (/speler/:id).
import { useLocation } from 'react-router'
import { api } from '@/api/client'
import { leesRoute } from '@/onderdelen/route'
import { Speler } from '@/views/speler/components/Speler'

const SpelerScherm = ({ los }: { los?: boolean }) => {
  const { pathname, search } = useLocation()
  const vraag = new URLSearchParams(search)
  const spot = vraag.get('spot')
  const naam = vraag.get('naam') ?? undefined
  const route = leesRoute(`#${pathname.replace(/^\/speler\//, '/afspelen/')}${search}`)
  if (route.scherm !== 'speler') return null
  const speler = <Speler key={route.releaseId} releaseId={route.releaseId} context={route.context} bestand={route.bestand} standalone={los} naam={naam} poster={spot ? api.spotAfbeeldingUrl(spot) : undefined} />
  return speler
}

export default SpelerScherm
