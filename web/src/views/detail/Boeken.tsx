// De boeken en strips van een release als lijst; PDF, EPUB en CBZ lees je meteen in de browser.
import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Alert, Button, ListGroup, Modal } from 'react-bootstrap'
import { grootte } from '@/onderdelen/opmaak'
import type { NzbInfo } from '@/api/typen'
import { bestandAdres } from '@/onderdelen/uitpakken'
import { inArchief, kort, opVolgorde } from './archief'
import { openBoek, type Boek } from './epub'
import BoekLezer from './BoekLezer'

const BOEK = /\.(pdf|epub|cbr|cbz|mobi|azw3?)$/i
const LEESBAAR = /\.(pdf|epub|cbz)$/i

type Open = { titel: string; url?: string; boek?: Boek }

const Post = ({ nzb, hoes }: { nzb: NzbInfo; hoes: string }) => {
  const los = nzb.bestanden.filter((b) => BOEK.test(b.naam)).map((b) => ({ naam: b.naam, bytes: b.grootte }))
  const ingepakt = !los.length && nzb.bestanden.some((b) => /\.(rar|r\d{2,3})$/i.test(b.naam))
  const archief = useQuery({ queryKey: ['boeken-inhoud', nzb.id], queryFn: () => inArchief(nzb.id), enabled: ingepakt, retry: false, staleTime: Infinity })
  const boeken = (ingepakt ? (archief.data ?? []).filter((b) => BOEK.test(b.naam)) : los).sort(opVolgorde)
  const [bezig, setBezig] = useState('')
  const [fout, setFout] = useState('')
  const [open, setOpen] = useState<Open | null>(null)
  useEffect(() => () => { if (open?.url) URL.revokeObjectURL(open.url) }, [open])

  const [stap, setStap] = useState('')
  const haalOp = async (naam: string) => {
    const antwoord = await fetch(await bestandAdres(nzb.id, naam, setStap))
    if (!antwoord.ok) throw new Error('Dit boek kon niet worden geopend.')
    return antwoord.blob()
  }

  const doe = async (naam: string, werk: (data: Blob) => Promise<void> | void) => {
    setBezig(naam)
    setFout('')
    try {
      await werk(await haalOp(naam))
    } catch (e) {
      setFout((e as Error).message)
    } finally {
      setBezig('')
      setStap('')
    }
  }

  // Eerst helemaal ophalen; daarna toont de browser de PDF, of pakken we de EPUB of CBZ zelf uit.
  const lees = (naam: string) => doe(naam, async (data) => {
    if (/\.pdf$/i.test(naam)) {
      if ((await data.slice(0, 5).text()) !== '%PDF-') throw new Error('Dit is geen geldig PDF-bestand.')
      setOpen({ titel: kort(naam), url: URL.createObjectURL(new Blob([data], { type: 'application/pdf' })) })
    } else setOpen({ titel: kort(naam), boek: await openBoek(await data.arrayBuffer(), /\.cbz$/i.test(naam)) })
  })

  const bewaar = (naam: string) => doe(naam, (data) => {
    const link = document.createElement('a')
    link.href = URL.createObjectURL(data)
    link.download = kort(naam)
    link.click()
    setTimeout(() => URL.revokeObjectURL(link.href), 10_000)
  })

  if (archief.isFetching) return <p role="status" className="mb-0">Inhoud van het archief lezen…</p>
  if (archief.isError) return <Alert variant="warning" className="mb-0">{archief.error.message} Download de release met DDL.</Alert>
  if (!boeken.length) return <p className="mb-0">Geen losse boeken gevonden. Download de release met DDL.</p>

  return (
    <>
      <div className="fw-bold mb-2">{boeken.length} {boeken.length === 1 ? 'boek' : 'boeken'}</div>
      {stap && <Alert variant="info" className="py-2" role="status">{stap}</Alert>}
      {fout && <Alert variant="danger" className="py-2">{fout}</Alert>}
      <ListGroup>
        {boeken.map((b, i) => (
          <ListGroup.Item key={b.naam} className="d-flex align-items-center gap-3 py-1">
            <span style={{ minWidth: '2rem' }}>{i + 1}</span>
            {/* ook de hoes en de titel openen het boek */}
            <button type="button" className="btn btn-link text-reset text-decoration-none text-start d-flex align-items-center gap-3 flex-grow-1 p-0" disabled={bezig !== '' || !LEESBAAR.test(b.naam)} title={LEESBAAR.test(b.naam) ? 'Lezen' : undefined} onClick={() => void lees(b.naam)}>
              <img src={hoes} alt="" loading="lazy" referrerPolicy="no-referrer" width={40} height={56} className="rounded flex-shrink-0" style={{ objectFit: 'cover' }} onError={(e) => { e.currentTarget.style.visibility = 'hidden' }} />
              <span className="text-break">
                <span className="d-block fw-bold">{kort(b.naam).replace(BOEK, '')}</span>
                <span className="small text-muted">{[BOEK.exec(b.naam)?.[1].toUpperCase(), b.bytes !== null ? grootte(b.bytes) : ''].filter(Boolean).join(' · ')}</span>
              </span>
            </button>
            {LEESBAAR.test(b.naam) && <Button size="sm" variant="success" className="text-nowrap" disabled={bezig !== ''} onClick={() => void lees(b.naam)}>{bezig === b.naam ? 'Ophalen…' : 'Lezen'}</Button>}
            <Button size="sm" variant="outline-secondary" disabled={bezig !== ''} aria-label={`${kort(b.naam)} downloaden`} title="Dit boek downloaden" onClick={() => void bewaar(b.naam)}>⬇</Button>
          </ListGroup.Item>
        ))}
      </ListGroup>
      {boeken.some((b) => !LEESBAAR.test(b.naam)) && <p className="small text-muted mt-2 mb-0">Lezen in de browser kan bij PDF, EPUB en CBZ. Andere soorten download je met ⬇.</p>}
      <Modal show={Boolean(open)} fullscreen onHide={() => setOpen(null)}>
        <Modal.Header closeButton><Modal.Title as="h2" className="h5 text-break">{open?.titel}</Modal.Title></Modal.Header>
        <Modal.Body className="p-0">{open?.url && <iframe src={open.url} title={open.titel} className="w-100 h-100 border-0" />}
          {open?.boek && <BoekLezer boek={open.boek} titel={open.titel} />}</Modal.Body>
      </Modal>
    </>
  )
}

type Props = { nzb: NzbInfo | undefined; hoes: string; laden: boolean; mislukt: boolean }

const Boeken = ({ nzb, hoes, laden, mislukt }: Props) => {
  if (nzb) return <Post key={nzb.id} nzb={nzb} hoes={hoes} />
  if (laden) return <p role="status" className="mb-0">NZB ophalen…</p>
  return <p className="mb-0">{mislukt ? 'De NZB kon niet worden opgehaald.' : 'Deze spot heeft geen NZB.'}</p>
}

export default Boeken
