// DDL (zelf downloaden, zonder SABnzbd) voor elke spot in de lijst; Afspelen alleen bij video.
import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { useQuery } from '@tanstack/react-query'
import { Button, Dropdown, Form } from 'react-bootstrap'
import { api } from '@/api/client'
import type { FilmInfo, Spot } from './types'

const nzbId = async (messageId: string) => (await api.spotNzb(messageId)).id

// Alles in één keer, één bestand, of een eigen selectie als zip.
const BestandenMenu = ({ id, naam, lijst, melding, knop }: { knop: string; id: string; naam: string; lijst: { nr: number; naam: string }[]; melding: string | null }) => {
  const [gekozen, setGekozen] = useState<number[]>([])
  return (
    <Dropdown className="d-inline-block me-1" autoClose="outside">
      <Dropdown.Toggle size="sm" className={knop} variant="primary" title={melding ?? undefined}>Opslaan ({lijst.length})</Dropdown.Toggle>
      <Dropdown.Menu popperConfig={{ strategy: 'fixed' }} renderOnMount className="py-0 text-start" style={{ maxHeight: '22rem', overflowY: 'auto' }}>
        <div className="sticky-top bg-body border-bottom">
          <Dropdown.Item className="fw-bold" href={api.downloadZipUrl(id, naam)} download>Alles ({lijst.length} bestanden, zip)</Dropdown.Item>
          <div className="d-flex align-items-center gap-2 px-3 pb-2">
            <Form.Check id={`alles-${id}`} label="Alles aanvinken" checked={gekozen.length === lijst.length} onChange={(e) => setGekozen(e.target.checked ? lijst.map((b) => b.nr) : [])} />
            {gekozen.length > 0
              ? <a className="btn btn-sm btn-primary ms-auto" href={api.downloadZipUrl(id, naam, gekozen)} download>Selectie ({gekozen.length})</a>
              : <Button size="sm" className="ms-auto" disabled>Selectie</Button>}
          </div>
        </div>
        {lijst.map((b) => (
          <div key={b.nr} className="d-flex align-items-center gap-2 px-3 py-1">
            <Form.Check aria-label={`Selecteer ${b.naam}`} checked={gekozen.includes(b.nr)} onChange={(e) => setGekozen(e.target.checked ? [...gekozen, b.nr] : gekozen.filter((n) => n !== b.nr))} />
            <a className="text-body text-nowrap" href={api.downloadBestandUrl(id, b.nr)} download={b.naam}>{b.naam}</a>
          </div>
        ))}
      </Dropdown.Menu>
    </Dropdown>
  )
}

const SpotDownloadKnoppen = ({ spot, info, video, meld, kaart }: { kaart?: boolean; spot: Pick<Spot, 'messageId' | 'titel'>; info: FilmInfo | null; video: boolean; meld: (tekst: string) => void }) => {
  const navigeer = useNavigate()
  // Op een kaart: pilvorm en een lichte knop, want daaronder ligt de afbeelding.
  const knop = kaart ? 'kaart-pil' : 'me-1'
  const [id, setId] = useState('')
  const [bezig, setBezig] = useState(false)
  const status = useQuery({
    queryKey: ['download', id],
    queryFn: ({ signal }) => api.downloadStatus(id, signal),
    enabled: Boolean(id),
    refetchInterval: (q) => (['klaar', 'fout'].includes(q.state.data?.fase ?? '') ? false : 1000),
  })
  const d = id ? status.data : undefined
  // De reden van een mislukte download zichtbaar maken.
  useEffect(() => { if (d?.fase === 'fout' && d.melding) meld(d.melding) }, [d?.fase, d?.melding])
  const loopt = Boolean(d && d.fase !== 'klaar' && d.fase !== 'fout')
  const klaar = d?.fase === 'klaar'
  const bestanden = useQuery({ queryKey: ['download-bestanden', id], queryFn: () => api.downloadBestanden(id), enabled: klaar, retry: false })
  const lijst = bestanden.data ?? []

  // Na een klik op DDL start het opslaan vanzelf zodra de server klaar is (meer bestanden: samen als zip).
  const opslaan = useRef(false)
  useEffect(() => {
    if (!opslaan.current || !klaar || bestanden.isPending) return
    opslaan.current = false
    const gevonden = bestanden.data ?? []
    if (!gevonden.length && !d?.video) return
    const link = document.createElement('a')
    link.href = gevonden.length > 1 ? api.downloadZipUrl(id, spot.titel) : gevonden.length ? api.downloadBestandUrl(id, gevonden[0].nr) : api.downloadStreamUrl(id)
    link.download = gevonden.length === 1 ? gevonden[0].naam : ''
    link.click()
  }, [klaar, bestanden.isPending, bestanden.data, d?.video, id, spot.titel])
  useEffect(() => { if (d?.fase === 'fout') opslaan.current = false }, [d?.fase])

  const doe = async (werk: () => Promise<void>) => {
    setBezig(true)
    meld('')
    try { await werk() } catch (e) { meld((e as Error).message) } finally { setBezig(false) }
  }
  const afspelen = () => doe(async () => {
    const params = new URLSearchParams({ titel: info?.titel ?? spot.titel, spot: spot.messageId, naam: spot.titel })
    if (info?.jaar) params.set('jaar', String(info.jaar))
    void navigeer(`/afspelen/${encodeURIComponent(await nzbId(spot.messageId))}?${params}`)
  })
  const download = () => doe(async () => {
    const nzb = await nzbId(spot.messageId)
    await api.downloadStart(nzb, undefined, true)
    opslaan.current = true
    setId(nzb)
    if (nzb === id) await status.refetch()
  })

  return (
    <>
      {video && <Button size="sm" className="me-1" variant="success" disabled={bezig} title="Afspelen" onClick={() => void afspelen()}>▶ Afspelen</Button>}
      {klaar && lijst.length > 1 ? (
        <BestandenMenu knop={knop} id={id} naam={spot.titel} lijst={lijst} melding={d.melding} />
      ) : klaar && (lijst.length === 1 || d.video) ? (
        <a className={`btn btn-sm btn-primary ${knop}`} href={lijst.length ? api.downloadBestandUrl(id, 0) : api.downloadStreamUrl(id)} download={lijst[0]?.naam ?? d.video ?? true} title={d.melding ?? 'Opslaan op deze computer'}>Opslaan</a>
      ) : (
        <Button size="sm" className={knop} variant={kaart ? 'light' : 'outline-primary'} disabled={bezig || loopt} title={d?.melding ?? 'Downloaden en op deze computer opslaan'} onClick={() => void download()}>
          {kaart && !loopt && <svg className="sa-icon kaart-icoon" aria-hidden="true"><use href="/icons/sprite.svg#download"></use></svg>}{kaart && !loopt && ' '}
          {loopt ? `${d!.fase} ${d!.procent}%` : d?.fase === 'fout' ? 'DDL mislukt' : 'DDL'}
        </Button>
      )}
    </>
  )
}

export default SpotDownloadKnoppen
