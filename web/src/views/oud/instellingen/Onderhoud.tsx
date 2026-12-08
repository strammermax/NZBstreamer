import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'

type Onderdeel = { items: number; bytes: number }
type Status = { spots: Onderdeel; afbeeldingen: Onderdeel }
const lees = async (): Promise<Status> => { const r = await fetch('/api/onderhoud/wissen'); if (!r.ok) throw new Error('Onderhoudsstatus kon niet worden opgehaald.') ; return r.json() as Promise<Status> }
const grootte = (n: number) => new Intl.NumberFormat('nl-NL', { style: 'unit', unit: 'byte', notation: 'compact' }).format(n)

export default function Onderhoud() {
  const cache = useQueryClient(); const status = useQuery({ queryKey: ['onderhoud', 'wissen'], queryFn: lees, retry: false })
  const [spots, zetSpots] = useState(false); const [afbeeldingen, zetAfbeeldingen] = useState(false); const [bevestiging, zetBevestiging] = useState(''); const [melding, zetMelding] = useState('')
  const wissen = useMutation({ mutationFn: async () => { const r = await fetch('/api/onderhoud/wissen', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ onderdelen: [...(spots ? ['spots'] : []), ...(afbeeldingen ? ['afbeeldingen'] : [])], bevestiging }) }); if (!r.ok) throw new Error('Wissen is niet gelukt; controleer de bevestiging en probeer opnieuw.'); return r.json() as Promise<{ gewist: string[]; waarschuwing: string | null }> }, onSuccess: async v => { zetMelding(v.waarschuwing ?? 'Gekozen gegevens gewist.'); zetBevestiging(''); await cache.invalidateQueries({ queryKey: ['onderhoud', 'wissen'] }) }, onError: e => zetMelding(e instanceof Error ? e.message : 'Wissen is niet gelukt.') })
  if (status.isPending) return <p role="status">Onderhoudsstatus laden…</p>
  if (status.isError) return <p role="alert">{status.error.message} Alleen beheerders hebben toegang.</p>
  return <section aria-label="Cache en database wissen" className="d-grid gap-3">
    <p>Dit verwijdert alleen de aangevinkte gegevens. Downloads, accounts, instellingen en plugininstellingen blijven bewaard.</p>
    <label className="form-check"><input className="form-check-input" type="checkbox" checked={spots} onChange={e => zetSpots(e.target.checked)} /> Spotdatabase ({status.data.spots.items.toLocaleString('nl-NL')} spots, {grootte(status.data.spots.bytes)})</label>
    <label className="form-check"><input className="form-check-input" type="checkbox" checked={afbeeldingen} onChange={e => zetAfbeeldingen(e.target.checked)} /> Afbeeldingcache ({status.data.afbeeldingen.items.toLocaleString('nl-NL')} bestanden, {grootte(status.data.afbeeldingen.bytes)})</label>
    <label>Typ WISSEN om door te gaan<input className="form-control" value={bevestiging} onChange={e => zetBevestiging(e.target.value)} /></label>
    {melding && <p role={wissen.isError ? 'alert' : 'status'}>{melding}</p>}
    <div><button className="btn btn-danger" type="button" disabled={(!spots && !afbeeldingen) || bevestiging !== 'WISSEN' || wissen.isPending} onClick={() => wissen.mutate()}>{wissen.isPending ? 'Wissen…' : 'Gekozen gegevens wissen'}</button></div>
  </section>
}
