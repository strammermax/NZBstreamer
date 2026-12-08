import { useState, type ReactNode } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Alert, Badge, Button, ButtonGroup, Form, ProgressBar, Table } from 'react-bootstrap'
import { ApiFout, haal } from '../../../api/client'
import ComponentCard from '@/components/ComponentCard'

type Totaal = { periode: string; gedownload: number; geserveerd: number; stream: number; download: number; nzb: number }
type Regel = { begin: number; eind: number; soort: string; nzbId: string; titel: string; gebruiker: string; bytes: number }
type Melding = { tijd: number; niveau: string; bron: string; tekst: string }
type Per = 'dag' | 'week' | 'maand'

const PER_PAGINA = 20
const SOORT: Record<string, string> = { stream: 'Gekeken', download: 'Download', nzb: 'NZB' }
const NIVEAU: Record<string, [string, string]> = { Information: ['Info', 'secondary'], Warning: ['Waarschuwing', 'warning'], Error: ['Fout', 'danger'], Critical: ['Ernstig', 'danger'] }
const opties = { retry: false, refetchInterval: 30_000, placeholderData: keepPreviousData } as const

function grootte(bytes: number) {
  const eenheden = ['B', 'kB', 'MB', 'GB', 'TB']
  const i = bytes > 0 ? Math.min(eenheden.length - 1, Math.floor(Math.log(bytes) / Math.log(1024))) : 0
  return `${(bytes / 1024 ** i).toLocaleString('nl-NL', { maximumFractionDigits: i > 2 ? 2 : 0 })} ${eenheden[i]}`
}
const tijd = (ms: number) => new Date(ms).toLocaleString('nl-NL', { dateStyle: 'short', timeStyle: 'short' })

function periodeNaam(periode: string, per: Per) {
  const dag = new Date(per === 'maand' ? `${periode}-01T12:00` : `${periode}T12:00`)
  if (per === 'maand') return dag.toLocaleDateString('nl-NL', { month: 'long', year: 'numeric' })
  if (per === 'dag') return dag.toLocaleDateString('nl-NL', { weekday: 'short', day: 'numeric', month: 'short' })
  // De server geeft bij een week de zondag; toon maandag t/m zondag.
  const kort = (d: Date) => d.toLocaleDateString('nl-NL', { day: 'numeric', month: 'short' })
  const maandag = new Date(dag)
  maandag.setDate(dag.getDate() - 6)
  return `${kort(maandag)} – ${kort(dag)}`
}

function Blok({ titel, laden, fout, children }: { titel: string; laden: boolean; fout: unknown; children: ReactNode }) {
  return <ComponentCard title={<h2>{titel}</h2>} toolbox zonderSluiten>
    <div className="panel-content" aria-label={titel}>
      {laden ? <p role="status" className="mb-0">Laden…</p>
        : fout ? <Alert variant="danger" className="mb-0">{fout instanceof ApiFout && fout.status === 403 ? 'Alleen een beheerder kan dit zien.' : 'Gegevens konden niet worden geladen.'}</Alert>
          : children}
    </div>
  </ComponentCard>
}

export function Verbruik() {
  const [per, setPer] = useState<Per>('dag')
  const [pagina, setPagina] = useState(1)
  const totalen = useQuery({ queryKey: ['verbruik-totalen', per], queryFn: () => haal<Totaal[]>(`/api/verbruik/totalen?per=${per}`), ...opties })
  const lijst = useQuery({ queryKey: ['verbruik', pagina], queryFn: () => haal<{ totaal: number; items: Regel[] }>(`/api/verbruik?pagina=${pagina}&perPagina=${PER_PAGINA}`), ...opties })
  const rijen = [...(totalen.data ?? [])].sort((a, b) => b.periode.localeCompare(a.periode))
  const hoogste = Math.max(1, ...rijen.flatMap(r => [r.gedownload, r.geserveerd]))
  const paginas = Math.max(1, Math.ceil((lijst.data?.totaal ?? 0) / PER_PAGINA))
  const balk = (bytes: number, kleur: string) => <>
    <div>{grootte(bytes)}</div>
    <ProgressBar now={(bytes / hoogste) * 100} variant={kleur} style={{ height: 4 }} />
  </>

  return <>
    <Blok titel="Verbruik" laden={totalen.isPending} fout={totalen.error}>
      <ButtonGroup size="sm" className="mb-2">
        {(['dag', 'week', 'maand'] as const).map(p => <Button key={p} variant={per === p ? 'primary' : 'outline-secondary'} aria-pressed={per === p} onClick={() => setPer(p)}>Per {p}</Button>)}
      </ButtonGroup>
      <p className="small text-muted">Gedownload is wat de server van Usenet haalt. Verstuurd is wat naar spelers en browsers gaat.</p>
      <div style={{ maxHeight: '22rem', overflow: 'auto' }}>
        <Table hover responsive className="align-middle mb-0">
          <thead><tr><th>Periode</th><th>Gedownload</th><th>Verstuurd</th><th className="text-end">Gekeken</th><th className="text-end">Downloads</th><th className="text-end">NZB</th></tr></thead>
          <tbody>{rijen.map(r => <tr key={r.periode}>
            <td className="text-nowrap">{periodeNaam(r.periode, per)}</td>
            <td style={{ minWidth: '8rem' }}>{balk(r.gedownload, 'info')}</td>
            <td style={{ minWidth: '8rem' }}>{balk(r.geserveerd, 'success')}</td>
            <td className="text-end text-nowrap">{grootte(r.stream)}</td>
            <td className="text-end text-nowrap">{grootte(r.download)}</td>
            <td className="text-end text-nowrap">{grootte(r.nzb)}</td>
          </tr>)}</tbody>
        </Table>
      </div>
    </Blok>
    <Blok titel="Wat is er verstuurd" laden={lijst.isPending} fout={lijst.error}>
      {!lijst.data?.totaal ? <p className="mb-0">Nog niets verstuurd.</p> : <>
        <Table hover responsive className="align-middle">
          <thead><tr><th>Wanneer</th><th>Titel</th><th>Soort</th><th>Gebruiker</th><th className="text-end">Grootte</th></tr></thead>
          <tbody>{lijst.data.items.map(r => <tr key={`${r.begin}-${r.nzbId}-${r.soort}-${r.gebruiker}`}>
            <td className="text-nowrap">{tijd(r.eind)}</td>
            <td className="text-break"><a href={`#/nzb/${encodeURIComponent(r.nzbId)}`}>{r.titel || r.nzbId}</a></td>
            <td>{SOORT[r.soort] ?? r.soort}</td>
            <td>{r.gebruiker || '—'}</td>
            <td className="text-end text-nowrap">{grootte(r.bytes)}</td>
          </tr>)}</tbody>
        </Table>
        <div className="d-flex align-items-center gap-2">
          <Button size="sm" variant="outline-secondary" disabled={pagina <= 1} onClick={() => setPagina(pagina - 1)}>Vorige</Button>
          <span className="small">Pagina {pagina} van {paginas}</span>
          <Button size="sm" variant="outline-secondary" disabled={pagina >= paginas} onClick={() => setPagina(pagina + 1)}>Volgende</Button>
        </div>
      </>}
    </Blok>
  </>
}

// Zonder https (een ander apparaat in je netwerk) bestaat navigator.clipboard niet.
async function naarKlembord(tekst: string) {
  if (navigator.clipboard) return navigator.clipboard.writeText(tekst)
  const vak = document.createElement('textarea')
  vak.value = tekst
  document.body.append(vak)
  vak.select()
  const gelukt = document.execCommand('copy')
  vak.remove()
  if (!gelukt) throw new Error('Kopiëren mislukt')
}

export function Logboek() {
  const [gekopieerd, setGekopieerd] = useState('')
  const [niveau, setNiveau] = useState('')
  const [zoek, setZoek] = useState('')
  const [minuten, setMinuten] = useState('')
  const vraag = new URLSearchParams()
  if (niveau) vraag.set('niveau', niveau)
  if (zoek.trim()) vraag.set('zoek', zoek.trim())
  if (minuten) vraag.set('minuten', minuten)
  const log = useQuery({ queryKey: ['logboek', niveau, zoek.trim(), minuten], queryFn: () => haal<Melding[]>(`/api/logboek?aantal=200&${vraag}`), ...opties })

  const kopieer = async () => {
    try {
      const antwoord = await fetch(`/api/logboek/bestand?${vraag}`)
      if (!antwoord.ok) throw new Error()
      await naarKlembord(await antwoord.text())
      setGekopieerd('Gekopieerd')
    } catch {
      setGekopieerd('Kopiëren mislukt')
    }
    setTimeout(() => setGekopieerd(''), 3000)
  }

  return <Blok titel="Logboek" laden={log.isPending} fout={log.error}>
    <div className="d-flex flex-wrap gap-2 mb-2">
      <Form.Select size="sm" className="w-auto" aria-label="Niveau" value={niveau} onChange={e => setNiveau(e.target.value)}>
        <option value="">Alle meldingen</option>
        <option value="Information">Info</option>
        <option value="Warning">Waarschuwingen</option>
        <option value="Error">Fouten</option>
      </Form.Select>
      <Form.Select size="sm" className="w-auto" aria-label="Periode" value={minuten} onChange={e => setMinuten(e.target.value)}>
        <option value="">Alle tijden</option>
        <option value="15">Laatste 15 minuten</option>
        <option value="30">Laatste 30 minuten</option>
        <option value="60">Laatste uur</option>
        <option value="360">Laatste 6 uur</option>
      </Form.Select>
      <Form.Control size="sm" className="w-auto" type="search" placeholder="Zoeken…" aria-label="Zoeken in het logboek" value={zoek} onChange={e => setZoek(e.target.value)} />
      <a className="btn btn-sm btn-outline-primary" href={`/api/logboek/bestand?${vraag}`} download="nzbstreamer-logboek.txt">Downloaden</a>
      <Button size="sm" variant="outline-primary" onClick={() => void kopieer()}>{gekopieerd || 'Kopiëren'}</Button>
    </div>
    {!log.data?.length ? <p className="mb-0">Geen meldingen.</p> : <div style={{ maxHeight: '28rem', overflow: 'auto' }}>
      <Table hover responsive size="sm" className="align-middle mb-0">
        <thead><tr><th>Tijd</th><th>Niveau</th><th>Melding</th></tr></thead>
        <tbody>{log.data.map((m, i) => <tr key={`${m.tijd}-${i}`}>
          <td className="text-nowrap">{tijd(m.tijd)}</td>
          <td><Badge bg={NIVEAU[m.niveau]?.[1] ?? 'secondary'}>{NIVEAU[m.niveau]?.[0] ?? m.niveau}</Badge></td>
          <td className="text-break"><div className="small text-muted">{m.bron}</div><div style={{ whiteSpace: 'pre-wrap' }}>{m.tekst}</div></td>
        </tr>)}</tbody>
      </Table>
    </div>}
  </Blok>
}
