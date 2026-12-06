import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiFout, api } from '../../api/client'
import type { BibliotheekInstellingen, BibliotheekItem, PluginStatus, SpotSyncStatus, Uitslag } from '../../api/typen'
import styles from './ServerStatus.module.css'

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

function Kaart({ titel, laden, fout, children }: { titel: string; laden: boolean; fout: boolean; children: React.ReactNode }) {
  return <section className={styles.kaart} aria-label={titel}>
    <h2>{titel}</h2>
    {laden ? <p role="status">Laden…</p> : fout ? <p role="alert">Gegevens konden niet worden geladen.</p> : children}
  </section>
}

const datum = (waarde: string | null) => waarde && Number.isFinite(Date.parse(waarde)) ? new Date(waarde).toLocaleString('nl-NL') : 'Nog niet gesynchroniseerd'

/** Overzichtspagina met onafhankelijke kaarten, zodat één API-storing de andere statusinformatie niet verbergt. */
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

  return <main className={styles.dashboard} aria-label="Overzicht">
    <h1>Overzicht</h1>
    <div className={styles.kaarten}>
      <Kaart titel="Server" laden={server.isPending} fout={server.isError}>
        <p>{server.data?.status === 'ok' ? 'Gezond' : 'Niet bereikbaar'}</p>
        {server.data?.versie && <p>Versie {server.data.versie}</p>}
      </Kaart>
      <Kaart titel="Spots" laden={spots.isPending} fout={spots.isError}>
        <p>{spots.data?.spots.toLocaleString('nl-NL') ?? 0} spots</p>
        <p>{spots.data?.bezig ? 'Synchronisatie bezig…' : datum(spots.data?.laatsteRonde ?? null)}</p>
        {spots.data?.fout && <p role="alert">{spots.data.fout}</p>}
        <button type="button" onClick={() => synchroniseren.mutate()} disabled={spots.data?.bezig || synchroniseren.isPending}>
          {synchroniseren.isPending ? 'Starten…' : 'Nu synchroniseren'}
        </button>
        {synchroniseren.isError && <p role="alert">Synchroniseren is niet gestart.</p>}
      </Kaart>
      <Kaart titel="Plugins" laden={plugins.isPending} fout={plugins.isError}>
        {!plugins.data?.length ? <p>Geen plugins geïnstalleerd.</p> : <ul className={styles.pluginLijst}>{plugins.data.map(plugin => <li key={plugin.id}>
          <strong>{plugin.id}</strong>: {plugin.draait ? 'draait' : plugin.fout ? `fout: ${plugin.fout}` : 'gestopt'} · {plugin.herstarts} herstarts
        </li>)}</ul>}
        <a href="#/plugins">Pluginbeheer openen</a>
      </Kaart>
      <Kaart titel="Bibliotheek" laden={bibliotheekInstellingen.isPending || (ingesteld && bibliotheek.isPending)} fout={bibliotheekInstellingen.isError || (ingesteld && bibliotheek.isError && !nietIngesteld)}>
        {nietIngesteld ? <><p>Niet ingesteld.</p><a href="#/instellingen">Bibliotheek instellen</a></> : <>
          <p>{bibliotheek.data?.length ?? 0} items</p>
          <p>{bibliotheek.data?.filter(item => item.automatisch).length ?? 0} automatisch toegevoegd</p>
          <a href="#/bibliotheek">Bibliotheek openen</a>
        </>}
      </Kaart>
      <Kaart titel="Usenet-check" laden={beschikbaarheid.isPending} fout={beschikbaarheid.isError}>
        {!uitslagen.length ? <p>Nog geen controles uitgevoerd.</p> : <ul className={styles.uitslagen}>{uitslagen.map(r => <li key={r.nzbId}>
          <a href={`#/nzb/${encodeURIComponent(r.nzbId)}`}>{r.compleet ? 'Compleet' : `${r.percentage.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}%`} · {r.ontbrekend} ontbrekend</a>
          <small>{datum(r.wanneer)}</small>
        </li>)}</ul>}
      </Kaart>
    </div>
  </main>
}
