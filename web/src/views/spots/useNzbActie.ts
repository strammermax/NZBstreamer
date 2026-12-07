// NZB downloaden of naar SABnzbd sturen, voor kaart en lijstregel.
import { useState } from 'react'

export function useNzbActie(messageId: string) {
  const [melding, setMelding] = useState('')
  const [bezig, setBezig] = useState(false)
  const doe = async (actie: 'nzb' | 'sab') => {
    setBezig(true)
    setMelding('')
    try {
      const spot = await fetch(`/api/spots/${encodeURIComponent(messageId)}/nzb`, { method: 'POST' })
      if (!spot.ok) throw new Error('NZB ophalen mislukt')
      const nzb = encodeURIComponent(((await spot.json()) as { id: string }).id)
      if (actie === 'nzb') window.location.href = `/api/nzb/${nzb}/bestand`
      else {
        const antwoord = await fetch(`/api/sabnzbd/nzb/${nzb}`, { method: 'POST' })
        if (!antwoord.ok) throw new Error('Sturen naar SABnzbd mislukt')
        setMelding('Naar SABnzbd gestuurd')
      }
    } catch (e) {
      setMelding((e as Error).message)
    } finally {
      setBezig(false)
    }
  }
  return { doe, bezig, melding }
}
