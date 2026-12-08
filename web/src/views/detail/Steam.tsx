import { useState, type FormEvent } from 'react'
import { Alert, Button, Card, Form } from 'react-bootstrap'
import { useQuery } from '@tanstack/react-query'
import { api } from '@/api/client'

export default function Steam({ id }: { id: string }) {
  const instellingen = useQuery({ queryKey: ['metadata-instellingen'], queryFn: api.metadataInstellingen, retry: false })
  const opslagSleutel=`steam-appid-${id}`
  const opgeslagen=()=>{try{const n=Number(sessionStorage.getItem(opslagSleutel));return Number.isSafeInteger(n)&&n>0?n:undefined}catch{return undefined}}
  const [appId, zetAppId] = useState<number | undefined>(opgeslagen)
  const [veld, zetVeld] = useState(()=>appId?.toString()??'')
  const spel = useQuery({ queryKey: ['steam-spel', id, appId], queryFn: () => api.steamInfo(id, appId), enabled: instellingen.data?.steamSleutelIngesteld === true, retry: false, staleTime: 60 * 60_000 })
  if (!instellingen.data?.steamSleutelIngesteld) return null
  const zoek = (e: FormEvent) => {
    e.preventDefault()
    const n = veld.trim() ? Number(veld) : undefined
    if (n !== undefined && (!Number.isSafeInteger(n) || n <= 0)) return
    zetAppId(n)
    try { if(n)sessionStorage.setItem(opslagSleutel,String(n));else sessionStorage.removeItem(opslagSleutel) } catch {}
  }
  return <Card className="mt-3 shadow-sm"><Card.Body>
    <h2 className="h5">Steam</h2>
    {spel.isPending && <p role="status">Steam-informatie ophalen…</p>}
    {spel.isError && <Alert variant="warning">Steam-informatie kon niet worden opgehaald.</Alert>}
    {spel.data && <>
      <div className="d-flex flex-wrap gap-2 align-items-baseline"><strong>{spel.data.naam}</strong>{spel.data.score !== null && <span>{spel.data.score}% positief · {spel.data.stemmen?.toLocaleString('nl-NL') ?? 0} beoordelingen</span>}<a href={spel.data.url} target="_blank" rel="noopener noreferrer">Bekijk in de Steam-winkel</a></div>
      {spel.data.screenshots.length > 0 && <div className="d-flex flex-wrap gap-2 mt-2">{spel.data.screenshots.map((url,i)=><a key={url} href={url} target="_blank" rel="noopener noreferrer"><img src={url} alt={`${spel.data.naam}, screenshot ${i+1}`} loading="lazy" style={{maxWidth:240,width:'100%',height:'auto'}} /></a>)}</div>}
    </>}
    {!spel.data && !spel.isPending && !spel.isError && <p>Geen Steam-titel gevonden. Vul eventueel zelf het AppID in.</p>}
    <Form className="d-flex gap-2 mt-3" onSubmit={zoek}><Form.Control type="number" min="1" step="1" aria-label="Steam AppID" placeholder="AppID corrigeren" value={veld} onChange={e=>zetVeld(e.target.value)} /><Button type="submit" variant="outline-primary">AppID gebruiken</Button><Button type="button" variant="outline-secondary" onClick={()=>{zetVeld('');zetAppId(undefined);try{sessionStorage.removeItem(opslagSleutel)}catch{}}}>Automatisch</Button></Form>
  </Card.Body></Card>
}
