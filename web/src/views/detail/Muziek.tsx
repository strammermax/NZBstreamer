// De audiobestanden van een release als afspeellijst; elk nummer komt rechtstreeks van de newsserver.
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Button, ListGroup } from 'react-bootstrap'
import { grootte } from '@/onderdelen/opmaak'
import type { NzbInfo } from '@/api/typen'
import { haal } from '@/api/client'
import { inArchief, kort, opVolgorde } from './archief'
import { useMuziekspeler } from '@/onderdelen/muziek/context'
import DownloadBestandKnop from '@/onderdelen/DownloadBestandKnop'
import { streamAdres } from '@/onderdelen/uitpakken'


const AUDIO = /\.(mp3|flac|m4a|aac|ogg|opus|wav)$/i
type MuziekAntwoord = { nummers: { nr: number; schijf: string | null; bestand: string; titel: string; artiest: string | null; album: string | null; jaar: number | null; duurSec: number | null; bytes: number; afspeelbaar: boolean; url: string }[]; hoes: string | null; downloadNodig: boolean; fase: string | null; procent: number | null }
const Hoes = ({ src }: { src: string }) => <img src={src} alt="" loading="lazy" referrerPolicy="no-referrer" width={40} height={40} className="rounded flex-shrink-0" style={{ objectFit: 'cover' }} onError={(e) => { e.currentTarget.style.visibility = 'hidden' }} />

const Post = ({ nzb, hoes }: { nzb: NzbInfo; hoes: string }) => {
  const cache = useQueryClient()
  const plugin = useQuery({ queryKey: ['muziek-plugin', nzb.id], queryFn: () => haal<MuziekAntwoord>(`/api/plugin/muziek/nummers/${encodeURIComponent(nzb.id)}`), retry: false, refetchInterval: q => q.state.data?.downloadNodig && q.state.data.fase && q.state.data.fase !== 'wachten' ? 1000 : false })
  const download = useMutation({ mutationFn: () => haal<unknown>(`/api/plugin/muziek/download/${encodeURIComponent(nzb.id)}`, { method: 'POST' }), onSuccess: () => void cache.invalidateQueries({ queryKey: ['muziek-plugin', nzb.id] }) })
  const { huidig, speel } = useMuziekspeler()
  const los = nzb.bestanden.filter((b) => AUDIO.test(b.naam)).map((b) => ({ naam: b.naam, bytes: b.grootte }))
  const ingepakt = !los.length && nzb.bestanden.some((b) => /\.(rar|r\d{2,3})$/i.test(b.naam))
  const archief = useQuery({ queryKey: ['muziek-inhoud', nzb.id], queryFn: () => inArchief(nzb.id), enabled: ingepakt, retry: false, staleTime: Infinity })
  if (plugin.data) {
    const cover = plugin.data.hoes ?? hoes
    const sporen = plugin.data.nummers.filter((n) => n.afspeelbaar).map((n) => ({ id: n.url, src: n.url, nzbId: nzb.id, bestand: n.bestand, titel: n.titel, hoes: cover }))
    return plugin.data.nummers.length ? <>
      <div className="d-flex flex-wrap align-items-center gap-2 mb-2"><span className="fw-bold me-auto">{plugin.data.nummers.length} {plugin.data.nummers.length === 1 ? 'nummer' : 'nummers'}</span><Button size="sm" variant="success" disabled={!sporen.length} onClick={() => speel(sporen, 0)}>▶ Alles afspelen</Button></div>
      <ListGroup>{plugin.data.nummers.map((n) => <ListGroup.Item key={`${n.nr}-${n.bestand}`} active={huidig?.bestand === n.bestand} className="d-flex align-items-center gap-2 py-1">
        <button type="button" className="btn btn-link text-reset text-decoration-none text-start d-flex align-items-center gap-3 flex-grow-1 p-0" disabled={!n.afspeelbaar} onClick={() => { const at = sporen.findIndex(s => s.bestand === n.bestand); if (at >= 0) speel(sporen, at) }}><span style={{ minWidth: '2rem' }}>{n.nr}</span><Hoes src={cover} /><span className="text-break me-auto"><span className="d-block fw-bold">{n.titel}</span><span className="small opacity-75">{[n.artiest,n.album,n.jaar,n.schijf,n.duurSec ? `${Math.floor(n.duurSec/60)}:${String(n.duurSec%60).padStart(2,'0')}` : '',n.bytes ? grootte(n.bytes) : '',!n.afspeelbaar && 'Niet afspeelbaar in browser'].filter(Boolean).join(' · ')}</span></span></button>
        {n.afspeelbaar && <Button size="sm" variant="outline-success" aria-label={`Voorbeeldfragment ${n.titel}`} onClick={() => { const at = sporen.findIndex(s => s.bestand === n.bestand); if (at >= 0) speel([{ ...sporen[at], voorbeeldSec: 30 }], 0) }}>▶ 30s</Button>}
        <DownloadBestandKnop nzbId={nzb.id} naam={n.bestand} label={n.titel} />
      </ListGroup.Item>)}</ListGroup>
    </> : plugin.data.downloadNodig ? <div className="d-flex align-items-center gap-2"><span>{plugin.data.fase && plugin.data.fase !== 'wachten' ? `${plugin.data.fase} · ${plugin.data.procent ?? 0}%` : 'Deze muziek moet eerst worden uitgepakt.'}</span>{(!plugin.data.fase || plugin.data.fase === 'wachten' || plugin.data.fase === 'fout') && <Button size="sm" variant="success" disabled={download.isPending} onClick={() => download.mutate()}>{download.isPending ? 'Starten…' : plugin.data.fase === 'fout' ? 'Opnieuw proberen' : 'Download en uitpakken'}</Button>}</div> : <p className="mb-0">Geen audiobestanden gevonden.</p>
  }
  const nummers = (ingepakt ? (archief.data ?? []).filter((b) => AUDIO.test(b.naam)) : los).sort(opVolgorde)
  const adres = (naam: string) => streamAdres(nzb.id, naam)
  const sporen = nummers.map((n) => ({ id: adres(n.naam), src: adres(n.naam), nzbId: nzb.id, bestand: n.naam, titel: kort(n.naam).replace(AUDIO, ''), hoes }))

  if (archief.isFetching) return <p role="status" className="mb-0">Inhoud van het archief lezen…</p>
  if (archief.isError) return <Alert variant="warning" className="mb-0">{archief.error.message} Download het album met DDL.</Alert>
  if (!nummers.length) return <p className="mb-0">Geen afspeelbare muziekbestanden gevonden. Download de release met DDL.</p>

  return (
    <>
      <div className="d-flex flex-wrap align-items-center gap-2 mb-2">
        <span className="fw-bold me-auto">{nummers.length} {nummers.length === 1 ? 'nummer' : 'nummers'}</span>
        <Button size="sm" variant="success" onClick={() => speel(sporen, 0)}>▶ Alles afspelen</Button>
      </div>
      <ListGroup>
        {nummers.map((n, i) => (
          <ListGroup.Item key={n.naam} active={huidig?.id === adres(n.naam)} className="d-flex align-items-center gap-2 py-1">
            <button type="button" className="btn btn-link text-reset text-decoration-none text-start d-flex align-items-center gap-3 flex-grow-1 p-0" aria-current={huidig?.id === adres(n.naam)} onClick={() => speel(sporen, i)}>
              <span style={{ minWidth: '2rem' }}>{i + 1}</span>
              <Hoes src={hoes} />
              <span className="text-break me-auto">
                <span className="d-block fw-bold">{kort(n.naam).replace(AUDIO, '')}</span>
                <span className="small opacity-75">{[n.naam.split(/[\\/]/).slice(0, -1).join(' / '), n.bytes !== null ? grootte(n.bytes) : ''].filter(Boolean).join(' · ')}</span>
              </span>
            </button>
            <Button size="sm" variant="outline-success" aria-label={`Voorbeeldfragment ${kort(n.naam).replace(AUDIO, '')}`} onClick={() => speel([{ ...sporen[i], voorbeeldSec: 30 }], 0)}>▶ 30s</Button>
            <DownloadBestandKnop nzbId={nzb.id} naam={n.naam} label={kort(n.naam)} />
          </ListGroup.Item>
        ))}
      </ListGroup>
    </>
  )
}

type Props = { nzb: NzbInfo | undefined; hoes: string; laden: boolean; mislukt: boolean }

const Muziek = ({ nzb, hoes, laden, mislukt }: Props) => {
  if (nzb) return <Post key={nzb.id} nzb={nzb} hoes={hoes} />
  if (laden) return <p role="status" className="mb-0">NZB ophalen…</p>
  return <p className="mb-0">{mislukt ? 'De NZB kon niet worden opgehaald.' : 'Deze spot heeft geen NZB.'}</p>
}

export default Muziek
