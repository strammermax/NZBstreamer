import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiFout, api } from '../../../api/client'
import type { BibliotheekInstellingen, BibliotheekItem, PluginStatus, SpotSyncStatus, Uitslag } from '../../../api/typen'
import styles from './ServerStatus.module.css'
import instellingenStijl from '../instellingen/Instellingen.module.css'
import ComponentCard from '@/components/ComponentCard'
import LiveVerkeer from '@/onderdelen/LiveVerkeer'
import { Logboek, Verbruik } from './VerbruikEnLogboek'
import { Alert, Badge, Button, Table } from 'react-bootstrap'

/** Toont of de server bereikbaar is; ververst elke 30 s. */
export function ServerStatus() {
  const { data, isPending, isError } = useQuery({
    queryKey: ['gezondheid'],
    queryFn: api.gezondheid,
    refetchInterval: 30_000,
  })
  const uitslagen = useQuery({ queryKey: ['beschikbaarheid-lijst'], queryFn: api.beschikbaarheidLijst, retry: false, refetchInterval: 60_000 })
  const serverLabel = isPending ? <span className={styles.status}>Server: verbinden…</span>
    : isError || data.status !== 'ok' ? <span className={`${styles.status} ${styles.fout}`}>Server: niet bereikbaar</span>
      : <span className={`${styles.status} ${styles.ok}`}>Server: ok (v{data.versie})</span>
  return <div className={styles.wrap}>
    {serverLabel}
    {Boolean(uitslagen.data?.length) && <details className={styles.overzicht}>
      <summary>Usenet: {uitslagen.data!.length} uitslagen</summary>
      <ul>{uitslagen.data!.slice(0, 10).map(r => <li key={r.nzbId}>
        <a href={`#/nzb/${encodeURIComponent(r.nzbId)}`}>{r.compleet ? 'Compleet' : `${r.percentage.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}%`} · {r.ontbrekend} ontbrekend</a>
      </li>)}</ul>
    </details>}
  </div>
}

const interval = () => document.visibilityState === 'visible' ? 30_000 : false
const kaartQuery = { refetchInterval: interval, refetchOnWindowFocus: true, retry: false } as const

function Paneel({ titel, laden, fout, children }: { titel: string; laden: boolean; fout: boolean; children: React.ReactNode }) {
  return <ComponentCard title={<h2>{titel}</h2>} toolbox zonderSluiten>
    <div className="panel-content" aria-label={titel}>
      {laden ? <p role="status" className="mb-0">Laden…</p> : fout ? <Alert variant="danger" className="mb-0">Gegevens konden niet worden geladen.</Alert> : children}
    </div>
  </ComponentCard>
}

const datum = (waarde: string | null) => waarde && Number.isFinite(Date.parse(waarde)) ? new Date(waarde).toLocaleString('nl-NL') : 'Nog niet gesynchroniseerd'

/** Statuspagina met onafhankelijke panelen, zodat één API-storing de andere statusinformatie niet verbergt. */
export function StatusOverzicht() {
  const cache = useQueryClient()
  const server = useQuery({ queryKey: ['dashboard-server'], queryFn: api.gezondheid, ...kaartQuery })
  const spots = useQuery<SpotSyncStatus>({ queryKey: ['dashboard-spots'], queryFn: api.spotsSyncStatus, ...kaartQuery })
  const plugins = useQuery<PluginStatus[]>({ queryKey: ['dashboard-plugins'], queryFn: api.pluginStatus, ...kaartQuery })
  const bibliotheekInstellingen = useQuery<BibliotheekInstellingen>({ queryKey: ['dashboard-bibliotheek-instellingen'], queryFn: api.bibliotheekInstellingen, ...kaartQuery })
  const bibliotheek = useQuery<BibliotheekItem[]>({ queryKey: ['dashboard-bibliotheek'], queryFn: api.bibliotheek, ...kaartQuery })
  const beschikbaarheid = useQuery<Uitslag[]>({ queryKey: ['dashboard-beschikbaarheid'], queryFn: api.beschikbaarheidLijst, ...kaartQuery })
  const synchroniseren = useMutation({
    mutationFn: api.spotsSyncStart,
    onSuccess: () => cache.invalidateQueries({ queryKey: ['dashboard-spots'] }),
  })
  const ingesteld = Boolean(bibliotheekInstellingen.data?.map?.trim() && bibliotheekInstellingen.data?.basisUrl?.trim())
  const nietIngesteld = !ingesteld || (bibliotheek.error instanceof ApiFout && bibliotheek.error.status === 409)
  const uitslagen = [...(beschikbaarheid.data ?? [])].sort((a, b) => Date.parse(b.wanneer) - Date.parse(a.wanneer)).slice(0, 10)

  return <main className={instellingenStijl.scherm}>
    <ComponentCard title={<h2>Server status <span className="fw-300"><i>Hoe draait alles</i></span></h2>} toolbox zonderSluiten>
      <div className="panel-content">
        <div className={`alert alert-success border-0 border-start border-4 border-success bg-success bg-opacity-10 text-body ${instellingenStijl.intro}`}>
          <p className="mb-1">Hier zie je of de server, het ophalen van spots, de plugins, de bibliotheek en de Usenet-controles goed werken, hoeveel er is gedownload en verstuurd, en wat de server meldt. De gegevens verversen elke 30 seconden.</p>
          <p className="mb-0"><strong>Waarom:</strong> als iets niet werkt, zie je hier snel welk onderdeel het is.</p>
        </div>
        <div className={instellingenStijl.kolommen}>
          <Paneel titel="Server" laden={server.isPending} fout={server.isError}>
            <p className="mb-1"><Badge bg={server.data?.status === 'ok' ? 'success' : 'danger'}>{server.data?.status === 'ok' ? 'Gezond' : 'Niet bereikbaar'}</Badge></p>
            {server.data?.versie && <p className="mb-0">Versie {server.data.versie}</p>}
          </Paneel>
          <Paneel titel="Spots" laden={spots.isPending} fout={spots.isError}>
            <p className="mb-1"><strong>{spots.data?.spots.toLocaleString('nl-NL') ?? 0}</strong> spots</p>
            <p className="text-muted">{spots.data?.bezig ? 'Synchronisatie bezig…' : datum(spots.data?.laatsteRonde ?? null)}</p>
            {spots.data?.fout && <Alert variant="danger">{spots.data.fout}</Alert>}
            <Button size="sm" onClick={() => synchroniseren.mutate()} disabled={spots.data?.bezig || synchroniseren.isPending}>
              {synchroniseren.isPending ? 'Starten…' : 'Nu synchroniseren'}
            </Button>
            {synchroniseren.isError && <Alert variant="danger" className="mt-2 mb-0">Synchroniseren is niet gestart.</Alert>}
          </Paneel>
          <Paneel titel="Plugins" laden={plugins.isPending} fout={plugins.isError}>
            {!plugins.data?.length ? <p>Geen plugins geïnstalleerd.</p> : <Table responsive className="align-middle">
              <thead><tr><th>Plugin</th><th>Status</th><th className="text-end">Herstarts</th></tr></thead>
              <tbody>{plugins.data.map(plugin => <tr key={plugin.id}>
                <td className="text-break">{plugin.id}</td>
                <td><Badge bg={plugin.draait ? 'success' : plugin.fout ? 'danger' : 'secondary'}>{plugin.draait ? 'Draait' : plugin.fout ? 'Fout' : 'Gestopt'}</Badge>{!plugin.draait && plugin.fout && <div className="small text-danger text-break">{plugin.fout}</div>}</td>
                <td className="text-end">{plugin.herstarts}</td>
              </tr>)}</tbody>
            </Table>}
            <a href="#/plugins">Pluginbeheer openen</a>
          </Paneel>
          <Paneel titel="Bibliotheek" laden={bibliotheekInstellingen.isPending || (ingesteld && bibliotheek.isPending)} fout={bibliotheekInstellingen.isError || (ingesteld && bibliotheek.isError && !nietIngesteld)}>
            {nietIngesteld ? <><p><Badge bg="secondary">Niet ingesteld</Badge></p><a href="#/instellingen?tab=bibliotheek">Bibliotheek instellen</a></> : <>
              <p className="mb-1"><strong>{bibliotheek.data?.length ?? 0}</strong> items</p>
              <p>{bibliotheek.data?.filter(item => item.automatisch).length ?? 0} automatisch toegevoegd</p>
              <a href="#/bibliotheek">Bibliotheek openen</a>
            </>}
          </Paneel>
          <Paneel titel="Usenet-check" laden={beschikbaarheid.isPending} fout={beschikbaarheid.isError}>
            {!uitslagen.length ? <p className="mb-0">Nog geen controles uitgevoerd.</p> : <Table hover responsive className="align-middle mb-0">
              <thead><tr><th>Uitslag</th><th className="text-end">Ontbrekend</th><th>Gecontroleerd</th></tr></thead>
              <tbody>{uitslagen.map(r => <tr key={r.nzbId}>
                <td><a href={`#/nzb/${encodeURIComponent(r.nzbId)}`}><Badge bg={r.compleet ? 'success' : 'warning'} text={r.compleet ? undefined : 'dark'}>{r.compleet ? 'Compleet' : `${r.percentage.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}%`}</Badge></a></td>
                <td className="text-end">{r.ontbrekend}</td>
                <td className="text-nowrap">{datum(r.wanneer)}</td>
              </tr>)}</tbody>
            </Table>}
          </Paneel>
        </div>
        <ComponentCard title={<h2>Live verkeer van NZBstreamer</h2>} toolbox zonderSluiten>
          <div className="panel-content">
            <p className="text-muted">Download van Usenet en upload van streams en bestanden. Elke twee seconden bijgewerkt.</p>
            <LiveVerkeer />
          </div>
        </ComponentCard>
        <Verbruik />
        <Logboek />
      </div>
    </ComponentCard>
  </main>
}
