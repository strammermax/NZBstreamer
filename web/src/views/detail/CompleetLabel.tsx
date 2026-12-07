// Groen "Fully complete" of rood "Incomplete" volgens de laatste controle; nooit gecontroleerd: niets.
import { useQuery } from '@tanstack/react-query'
import { Badge } from 'react-bootstrap'
import { api } from '@/api/client'
import { leesNzbVanSpot } from '@/onderdelen/nzbVanSpot'

const CompleetLabel = ({ spotId }: { spotId: string }) => {
  const nzb = useQuery({ queryKey: ['nzb-van-spot', spotId], queryFn: () => leesNzbVanSpot(spotId), staleTime: 0 })
  const uitslag = useQuery({ queryKey: ['beschikbaarheid', nzb.data], queryFn: () => api.beschikbaarheid(nzb.data!), enabled: Boolean(nzb.data), retry: false }).data
  if (!uitslag || typeof uitslag.compleet !== 'boolean') return null
  const wanneer = new Date(uitslag.wanneer).toLocaleString('nl-NL', { dateStyle: 'medium', timeStyle: 'short' })
  return uitslag.compleet ? (
    <Badge bg="success" title={`Gecontroleerd op ${wanneer}`}>Fully complete</Badge>
  ) : (
    <Badge bg="danger" title={`${uitslag.percentage.toLocaleString('nl-NL')}% aanwezig, gecontroleerd op ${wanneer}`}>Incomplete</Badge>
  )
}

export default CompleetLabel
