// Een geopende NZB zonder spot: afspelen, downloaden, controleren en de bestandslijst.
import { Link, useParams } from 'react-router'
import { useMutation, useQuery } from '@tanstack/react-query'
import { Alert, Badge, Button, Card, ProgressBar, Table } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'
import { api } from '@/api/client'
import { grootte } from '@/onderdelen/opmaak'
import { UsenetBeschikbaarheid } from '@/onderdelen/UsenetBeschikbaarheid'
import { BibliotheekKnop } from '@/onderdelen/BibliotheekKnop'
import PluginActieKnoppen from '@/onderdelen/PluginActieKnoppen'
import { useSabIngebouwd } from '@/onderdelen/pluginActies'

const FASE: Record<string, string> = { wachten: 'Wachten…', downloaden: 'Downloaden…', herstellen: 'Herstellen…', uitpakken: 'Uitpakken…' }

const Inhoud = ({ id }: { id: string }) => {
  const q = useQuery({ queryKey: ['nzb', id], queryFn: () => api.nzb(id) })
  const sabAan = useSabIngebouwd()
  const sab = useMutation({ mutationFn: () => api.sabnzbdNzbToevoegen(id) })
  const download = useQuery({
    queryKey: ['download', id], queryFn: () => api.downloadStatus(id), retry: false,
    refetchInterval: (s) => (s.state.data && !['klaar', 'fout'].includes(s.state.data.fase) ? 1500 : false),
  })
  if (q.isPending) return <p role="status">NZB laden…</p>
  if (q.isError) return <Alert variant="danger">{q.error.message}</Alert>
  const nzb = q.data
  const rar = nzb.bestanden.some((b) => /\.(rar|r\d{2,3})$/i.test(b.naam))
  const naam = nzb.video || nzb.bestanden[0]?.naam || 'NZB'
  const d = download.data
  const speler = `/afspelen/${encodeURIComponent(id)}`
  return (
    <>
      <PageMeta title={naam} />
      <h1 className="subheader-title text-break">{naam}</h1>
      <Card className="shadow-sm mb-3">
        <Card.Body className="d-flex flex-wrap align-items-center gap-2">
          <Link className="btn btn-sm btn-success" to={speler}>▶ {d?.fase === 'klaar' ? 'Afspelen (gedownload)' : 'Afspelen'}</Link>
          <span className="detail-oud"><BibliotheekKnop nzbId={id} /></span>
          <a className="btn btn-sm btn-outline-primary" href={api.nzbBestandUrl(id)} download={`${id}.nzb`}>NZB</a>
          {sabAan && <Button size="sm" disabled={sab.isPending} onClick={() => sab.mutate()}>{sab.isPending ? 'Versturen…' : 'SABnzbd'}</Button>}
          <PluginActieKnoppen nzbId={id} />
          <div className="ms-auto"><UsenetBeschikbaarheid nzbId={id} /></div>
        </Card.Body>
      </Card>
      {sab.isError && <Alert variant="danger">{sab.error.message}</Alert>}
      {sab.isSuccess && <Alert variant="success">Verzonden naar SABnzbd: {sab.data.naam}</Alert>}
      {nzb.wachtwoord && <Alert variant="info">🔑 Wachtwoord zit in de NZB</Alert>}
      {nzb.video === null && rar && <Alert variant="info">Deze release moet eerst volledig worden gedownload om af te spelen.</Alert>}
      {d && !['klaar', 'fout'].includes(d.fase) && <Card body className="mb-3" role="status">{FASE[d.fase] ?? d.fase} {d.procent}%<ProgressBar now={d.procent} className="mt-1" /></Card>}
      {d?.fase === 'fout' && <Alert variant="danger">{d.melding || 'Downloaden is mislukt.'}</Alert>}
      <Card className="shadow-sm">
        <Card.Header className="fw-bold">Bestanden ({nzb.bestanden.length})</Card.Header>
        <Table hover responsive className="mb-0 align-middle">
          <tbody>
            {nzb.bestanden.map((b, i) => (
              <tr key={`${b.naam}-${i}`}>
                <td className="text-break">{b.naam}{b.ontbrekend > 0 && <Badge bg="warning" text="dark" className="ms-2">⚠ {b.ontbrekend} ontbrekend</Badge>}</td>
                <td className="text-nowrap text-end">{grootte(b.grootte)}</td>
                <td className="text-nowrap text-end">{/\.(mkv|mp4|avi|m4v|mov|wmv)$/i.test(b.naam) && <Link to={`${speler}?bestand=${encodeURIComponent(b.naam)}`}>▶ Afspelen</Link>}</td>
              </tr>
            ))}
          </tbody>
        </Table>
      </Card>
    </>
  )
}

const NzbPagina = () => {
  const { id = '' } = useParams()
  return <div className="content-wrapper"><Inhoud key={id} id={id} /></div>
}

export default NzbPagina
