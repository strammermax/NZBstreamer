// De bestanden in een NZB, elk met een eigen knop voor SABnzbd en NZB.
import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Alert, Badge, Button, Table } from 'react-bootstrap'
import { api } from '@/api/client'
import type { NzbInfo } from '@/api/typen'
import { grootte } from '@/onderdelen/opmaak'
import { alleenBestand } from './nzbBestand'

const icoon = (naam: string) => (/\.(mkv|mp4|avi|m4v|mov|wmv)$/i.test(naam) ? 'film' : /\.(rar|r\d{2,3}|7z|zip)$/i.test(naam) ? 'archive' : 'file')

type Echt = { naam: string; grootte: number | null; versleuteld: boolean }

async function haalInhoud(id: string): Promise<Echt[]> {
  const antwoord = await fetch(`/api/nzb/${encodeURIComponent(id)}/inhoud`)
  const gegevens = (await antwoord.json().catch(() => null)) as { bestanden?: Echt[]; melding?: string } | null
  if (!antwoord.ok || !gegevens?.bestanden) throw new Error(gegevens?.melding ?? 'De inhoud kon niet worden gelezen.')
  return gegevens.bestanden
}

const isRar = (naam: string) => /\.(rar|r\d{2,3})$/i.test(naam)
const kort = (naam: string) => naam.split(/[\\/]/).pop() ?? naam

const Bestanden = ({ nzb, sab }: { nzb: NzbInfo; sab: boolean }) => {
  const [bezig, setBezig] = useState<number | null>(null)
  const [melding, setMelding] = useState<{ goed: boolean; tekst: string } | null>(null)
  // Pas ophalen na een klik: het kost een paar artikelen van de newsserver.
  const echt = useQuery({ queryKey: ['nzb-inhoud', nzb.id], queryFn: () => haalInhoud(nzb.id), enabled: false, retry: false, staleTime: Infinity })
  const enige = echt.data?.length === 1 ? kort(echt.data[0].naam) : null

  const doe = async (nummer: number, actie: 'nzb' | 'sab') => {
    setBezig(nummer)
    setMelding(null)
    try {
      const antwoord = await fetch(api.nzbBestandUrl(nzb.id))
      if (!antwoord.ok) throw new Error('De NZB kon niet worden opgehaald.')
      const naam = `${nzb.bestanden[nummer].naam}.nzb`
      const los = new File([alleenBestand(await antwoord.text(), nzb.bestanden[nummer].naam)], naam, { type: 'application/x-nzb' })
      if (actie === 'nzb') {
        const link = document.createElement('a')
        link.href = URL.createObjectURL(los)
        link.download = naam
        link.click()
        setTimeout(() => URL.revokeObjectURL(link.href), 10_000)
      } else {
        const nieuw = await api.nzbOpenen(los)
        const uit = await api.sabnzbdNzbToevoegen(nieuw.id)
        setMelding({ goed: true, tekst: `Verzonden naar SABnzbd: ${uit.naam}` })
      }
    } catch (e) {
      setMelding({ goed: false, tekst: (e as Error).message })
    } finally {
      setBezig(null)
    }
  }

  // Het bestand zelf, rechtstreeks van de newsserver (ook uit een RAR zonder compressie).
  const download = async (naam: string) => {
    setBezig(-1)
    setMelding(null)
    const adres = `/api/stream/${encodeURIComponent(nzb.id)}?bestand=${encodeURIComponent(naam)}`
    try {
      // Eerst één byte: zo zie je een melding in plaats van een mislukt bestand.
      const proef = await fetch(adres, { headers: { Range: 'bytes=0-0' } })
      if (!proef.ok) {
        const fout = (await proef.json().catch(() => null)) as { melding?: string } | null
        throw new Error(fout?.melding ?? 'Dit bestand kon niet worden geopend.')
      }
      await proef.arrayBuffer()
      const link = document.createElement('a')
      link.href = adres
      link.download = kort(naam)
      link.click()
    } catch (e) {
      setMelding({ goed: false, tekst: (e as Error).message })
    } finally {
      setBezig(null)
    }
  }

  return (
    <>
      <div className="d-flex flex-wrap align-items-baseline gap-2 mb-2">
        <span className="fw-bold me-auto">Inhoud van deze NZB ({nzb.bestanden.length} bestanden)</span>
        {nzb.bestanden.some((b) => isRar(b.naam)) && !echt.data && (
          <Button size="sm" variant="outline-success" disabled={echt.isFetching} onClick={() => void echt.refetch()}>
            {echt.isFetching ? 'Inhoud lezen…' : 'Onthul echte inhoud in RAR'}
          </Button>
        )}
        <small className="text-muted">Download losse bestanden met {sab ? 'SAB of ' : ''}NZB</small>
      </div>
      {echt.isError && <Alert variant="warning" className="py-2">{echt.error.message}</Alert>}
      {echt.data && (
        <Alert variant="success" className="py-2">
          <strong>Echte inhoud onthuld ({echt.data.length} {echt.data.length === 1 ? 'bestand' : 'bestanden'} in archief)</strong>
          {echt.data.map((e) => (
            <div key={e.naam} className="d-flex align-items-center gap-2 mt-1">
              <span className="text-break me-auto">{e.naam}</span>
              {e.grootte !== null && <span className="text-nowrap">{grootte(e.grootte)}</span>}
              <Badge bg="success">{e.versleuteld ? 'Versleuteld' : 'Ingepakt'}</Badge>
              <Button size="sm" variant="success" disabled={bezig !== null} aria-label={`${kort(e.naam)} downloaden`} onClick={() => void download(e.naam)}>
                {bezig === -1 ? 'Openen…' : 'Downloaden'}
              </Button>
            </div>
          ))}
        </Alert>
      )}
      {melding && <Alert variant={melding.goed ? 'success' : 'danger'} className="py-2">{melding.tekst}</Alert>}
      <Table hover size="sm" className="mb-0 align-middle">
        <tbody>
          {nzb.bestanden.map((b, i) => (
            <tr key={`${b.naam}-${i}`}>
              <td className="text-break">
                <svg className="sa-icon knop-icoon me-1" aria-hidden="true"><use href={`/icons/sprite.svg#${icoon(b.naam)}`}></use></svg>
                {enige && isRar(b.naam) ? <><strong className="text-success">{enige}</strong> <small className="text-muted">({b.naam})</small></> : b.naam}
                {b.ontbrekend > 0 && <Badge bg="danger" className="ms-2">{b.ontbrekend} ontbreekt</Badge>}
              </td>
              <td className="text-end text-nowrap">{grootte(b.grootte)}</td>
              <td className="text-end text-nowrap" style={{ width: '1%' }}>
                {!isRar(b.naam) && !/.par2$/i.test(b.naam) && <Button size="sm" variant="outline-success" className="me-1" disabled={bezig !== null} aria-label={`${b.naam} downloaden`} onClick={() => void download(b.naam)}>Bestand</Button>}
                {sab && <Button size="sm" variant="success" className="me-1" disabled={bezig !== null} aria-label={`${b.naam} naar SABnzbd`} onClick={() => void doe(i, 'sab')}>SAB</Button>}
                <Button size="sm" variant="outline-primary" disabled={bezig !== null} aria-label={`NZB van ${b.naam} downloaden`} onClick={() => void doe(i, 'nzb')}>{bezig === i ? '…' : 'NZB'}</Button>
              </td>
            </tr>
          ))}
        </tbody>
      </Table>
    </>
  )
}

export default Bestanden
