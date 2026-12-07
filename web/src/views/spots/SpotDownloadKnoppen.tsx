// Afspelen en DDL (zelf downloaden, zonder SABnzbd) voor een videospot in de lijst.
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { Button } from 'react-bootstrap'
import { api } from '@/api/client'
import type { FilmInfo, Spot } from './types'

const nzbId = async (messageId: string) => (await api.spotNzb(messageId)).id

const SpotDownloadKnoppen = ({ spot, info, meld }: { spot: Spot; info: FilmInfo | null; meld: (tekst: string) => void }) => {
  const navigeer = useNavigate()
  const [id, setId] = useState('')
  const [bezig, setBezig] = useState(false)
  const status = useQuery({
    queryKey: ['download', id],
    queryFn: ({ signal }) => api.downloadStatus(id, signal),
    enabled: Boolean(id),
    refetchInterval: (q) => (['klaar', 'fout'].includes(q.state.data?.fase ?? '') ? false : 1000),
  })
  const d = id ? status.data : undefined
  const loopt = Boolean(d && d.fase !== 'klaar' && d.fase !== 'fout')

  const doe = async (werk: () => Promise<void>) => {
    setBezig(true)
    meld('')
    try { await werk() } catch (e) { meld((e as Error).message) } finally { setBezig(false) }
  }
  const afspelen = () => doe(async () => {
    const params = new URLSearchParams({ titel: info?.titel ?? spot.titel, spot: spot.messageId, naam: spot.titel })
    if (info?.jaar) params.set('jaar', String(info.jaar))
    navigeer(`/afspelen/${encodeURIComponent(await nzbId(spot.messageId))}?${params}`)
  })
  const download = () => doe(async () => {
    const nzb = await nzbId(spot.messageId)
    await api.downloadStart(nzb)
    setId(nzb)
    if (nzb === id) await status.refetch()
  })

  return (
    <>
      <Button size="sm" className="me-1" variant="success" disabled={bezig} title="Afspelen" onClick={() => void afspelen()}>▶ Afspelen</Button>
      {d?.fase === 'klaar' ? (
        <a className="btn btn-sm btn-primary me-1" href={api.downloadStreamUrl(id)} download={d.video ?? true} title="Video opslaan op deze computer">Opslaan</a>
      ) : (
        <Button size="sm" className="me-1" variant="outline-primary" disabled={bezig || loopt} title={d?.melding ?? 'Direct downloaden (zonder SABnzbd)'} onClick={() => void download()}>
          {loopt ? `${d!.fase} ${d!.procent}%` : d?.fase === 'fout' ? 'DDL mislukt' : 'DDL'}
        </Button>
      )}
    </>
  )
}

export default SpotDownloadKnoppen
