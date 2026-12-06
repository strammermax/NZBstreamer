import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { verbindingenApi, VeldenFout, type SnelheidMeting, type Verbindingen, type VerbindingenWijziging, type VerbindingsTest } from '../../api/verbindingen'
import { leesRecenteNzbs, type RecenteNzb } from '../../api/recenteNzbs'
import styles from './Instellingen.module.css'

const later = ['Synchroniseren', 'Filters', 'Weergave', 'Downloaden', 'Server', 'Plugins']
const queryKey = ['instellingen', 'verbindingen'] as const
const getalvelden = [
  { naam: 'poort', label: 'Poort', min: 1, max: 65535 },
  { naam: 'maxVerbindingen', label: 'Maximum verbindingen', min: 1 },
  { naam: 'syncVerbindingen', label: 'Verbindingen voor synchroniseren', min: 1, max: 4 },
  { naam: 'retentieJaren', label: 'Retentie in jaren', min: 0 },
] as const

function beginwaarden(bron: Verbindingen) {
  return {
    host: bron.host,
    poort: String(bron.poort || 563),
    ssl: bron.ssl,
    gebruiker: bron.gebruiker ?? '',
    wachtwoord: null as string | null,
    maxVerbindingen: String(bron.maxVerbindingen),
    syncVerbindingen: String(bron.syncVerbindingen),
    retentieJaren: bron.retentieJaren?.toString() ?? '',
  }
}

export function Instellingen() {
  const cache = useQueryClient()
  const query = useQuery({
    queryKey,
    queryFn: ({ signal }) => verbindingenApi.lees(signal),
    retry: false,
    refetchOnWindowFocus: false,
  })

  return (
    <main className={styles.scherm}>
      <h2>Instellingen</h2>
      <div className={styles.tabs} role="tablist" aria-label="Instellingen">
        <button type="button" role="tab" id="verbindingen-tab" aria-selected="true" aria-controls="verbindingen-paneel">Verbindingen</button>
        {later.map(tab => <button key={tab} type="button" role="tab" aria-selected="false" disabled title="Komt later">{tab}<small>Komt later</small></button>)}
      </div>
      <section id="verbindingen-paneel" role="tabpanel" aria-labelledby="verbindingen-tab" className={styles.paneel}>
        {query.isPending && <p role="status">Verbindingen laden…</p>}
        {query.isError && !query.data && (
          <div role="alert">
            <p>De verbindingsinstellingen konden niet worden geladen.</p>
            <button type="button" onClick={() => void query.refetch()}>Opnieuw proberen</button>
          </div>
        )}
        {query.data && <Formulier bron={query.data} bijwerken={waarden => cache.setQueryData(queryKey, waarden)} />}
      </section>
    </main>
  )
}

function Veld({ naam, label, fout, kinderen }: { naam: string; label: string; fout?: string; kinderen: ReactNode }) {
  return (
    <div className={styles.veld}>
      <label htmlFor={naam}>{label}</label>
      {kinderen}
      {fout && <span id={`${naam}-fout`} className={styles.fout}>{fout}</span>}
    </div>
  )
}

function Formulier({ bron, bijwerken }: { bron: Verbindingen; bijwerken: (waarden: Verbindingen) => void }) {
  const [waarden, zetWaarden] = useState(() => beginwaarden(bron))
  const [wijzigWachtwoord, zetWijzigWachtwoord] = useState(false)
  const [bezig, zetBezig] = useState<'test' | 'opslaan' | null>(null)
  const [fouten, zetFouten] = useState<Record<string, string>>({})
  const [melding, zetMelding] = useState('')
  const [actieFout, zetActieFout] = useState('')
  const [test, zetTest] = useState<VerbindingsTest | null>(null)
  const [recenteNzbs] = useState(leesRecenteNzbs)

  function wijzig<K extends keyof typeof waarden>(naam: K, waarde: typeof waarden[K]) {
    zetWaarden(huidig => ({ ...huidig, [naam]: waarde }))
    zetFouten(huidig => ({ ...huidig, [naam]: '' }))
    zetMelding('')
    zetActieFout('')
    zetTest(null)
  }

  function foutProps(naam: string) {
    return fouten[naam] ? { 'aria-invalid': true, 'aria-describedby': `${naam}-fout` } : {}
  }

  async function uitvoeren(actie: 'test' | 'opslaan') {
    if (bezig) return
    const invoer: VerbindingenWijziging = {
      ...waarden,
      host: waarden.host.trim(),
      poort: Number(waarden.poort),
      gebruiker: waarden.gebruiker.trim() || null,
      maxVerbindingen: Number(waarden.maxVerbindingen),
      syncVerbindingen: Number(waarden.syncVerbindingen),
      retentieJaren: waarden.retentieJaren === '' ? null : Number(waarden.retentieJaren),
    }
    const ongeldigeGetallen = Object.fromEntries(getalvelden
      .filter(({ naam }) => invoer[naam] !== null && !Number.isSafeInteger(invoer[naam]))
      .map(({ naam }) => [naam, 'Vul een geheel getal in.']))
    if (Object.keys(ongeldigeGetallen).length > 0) {
      zetFouten(ongeldigeGetallen)
      zetActieFout('Controleer de gemarkeerde velden.')
      return
    }

    zetBezig(actie)
    zetFouten({})
    zetMelding('')
    zetActieFout('')
    zetTest(null)

    try {
      if (actie === 'test') {
        zetTest(await verbindingenApi.test(invoer))
        return
      }

      await verbindingenApi.opslaan(invoer)
      // Laat het ingevoerde geheim meteen los zodra de server het heeft verwerkt.
      zetWaarden(huidig => ({ ...huidig, wachtwoord: null }))
      zetWijzigWachtwoord(false)
      zetMelding('Opgeslagen')
      try {
        const vernieuwd = await verbindingenApi.lees()
        bijwerken(vernieuwd)
        zetWaarden(beginwaarden(vernieuwd))
      } catch {
        bijwerken({
          ...bron,
          wachtwoordIngesteld: invoer.wachtwoord === null ? bron.wachtwoordIngesteld : invoer.wachtwoord !== '',
        })
        zetActieFout('De opgeslagen instellingen konden niet opnieuw worden geladen.')
      }
    } catch (fout) {
      if (fout instanceof VeldenFout) {
        zetFouten(fout.fouten)
        zetActieFout(fout.message)
      } else {
        zetActieFout(actie === 'test' ? 'De verbindingstest kon niet worden uitgevoerd.' : 'Opslaan is mislukt.')
      }
    } finally {
      zetBezig(null)
    }
  }

  function toonGetal(veld: typeof getalvelden[number]) {
    return (
      <Veld key={veld.naam} naam={veld.naam} label={veld.label} fout={fouten[veld.naam]} kinderen={
        <input id={veld.naam} type="number" min={veld.min} max={'max' in veld ? veld.max : undefined}
          step={1}
          placeholder={veld.naam === 'retentieJaren' ? 'Onbekend' : undefined}
          value={waarden[veld.naam]} onChange={event => wijzig(veld.naam, event.target.value)} {...foutProps(veld.naam)} />
      } />
    )
  }

  const afgeleid = Number(waarden.maxVerbindingen) - Number(waarden.syncVerbindingen)
  const toonIngesteld = bron.wachtwoordIngesteld && !wijzigWachtwoord
  function gebruikVerbindingen(aantal: number) { wijzig('maxVerbindingen', String(aantal)) }
  return (
    <form noValidate onSubmit={event => { event.preventDefault(); void uitvoeren('opslaan') }}>
      <fieldset disabled={bezig !== null} className={styles.velden}>
        <legend>Newsserver</legend>
        <Veld naam="host" label="Host" fout={fouten.host} kinderen={
          <input id="host" value={waarden.host} onChange={event => wijzig('host', event.target.value)} {...foutProps('host')} />
        } />
        {toonGetal(getalvelden[0])}
        <Veld naam="ssl" label="SSL" fout={fouten.ssl} kinderen={
          <input id="ssl" type="checkbox" checked={waarden.ssl} onChange={event => wijzig('ssl', event.target.checked)} {...foutProps('ssl')} />
        } />
        {!waarden.ssl && <p className={styles.waarschuwing}>Alleen voor tests op deze computer</p>}
        <Veld naam="gebruiker" label="Gebruikersnaam" fout={fouten.gebruiker} kinderen={
          <input id="gebruiker" autoComplete="off" value={waarden.gebruiker} onChange={event => wijzig('gebruiker', event.target.value)} {...foutProps('gebruiker')} />
        } />
        <Veld naam="wachtwoord" label="Wachtwoord" fout={fouten.wachtwoord} kinderen={
          <div className={styles.wachtwoord}>
            {toonIngesteld
              ? <span id="wachtwoord">•••••• (ingesteld)</span>
              : <input id="wachtwoord" type="password" autoComplete="new-password" value={waarden.wachtwoord ?? ''}
                  onChange={event => wijzig('wachtwoord', event.target.value === '' ? null : event.target.value)} {...foutProps('wachtwoord')} />}
            {toonIngesteld && <button type="button" onClick={() => zetWijzigWachtwoord(true)}>Wijzigen</button>}
            {(bron.wachtwoordIngesteld || waarden.wachtwoord) &&
              <button type="button" onClick={() => { zetWijzigWachtwoord(true); wijzig('wachtwoord', '') }}>Wissen</button>}
          </div>
        } />
        {waarden.wachtwoord === '' && <p>Het wachtwoord wordt gewist bij opslaan.</p>}
        {getalvelden.slice(1).map(toonGetal)}
        <output className={styles.afgeleid}>Streamen/downloaden: {afgeleid} verbindingen</output>
        <div className={styles.acties}>
          <button type="button" onClick={() => void uitvoeren('test')}>{bezig === 'test' ? 'Verbinding testen…' : 'Test verbinding'}</button>
          <button type="submit">{bezig === 'opslaan' ? 'Opslaan…' : 'Opslaan'}</button>
        </div>
      </fieldset>
      <Snelheidstest recenteNzbs={recenteNzbs} maximum={bron.maxVerbindingen} gebruik={gebruikVerbindingen} />
      {melding && <p role="status">{melding}</p>}
      {actieFout && <p role="alert" className={styles.fout}>{actieFout}</p>}
      {test && (test.ok
        ? <p role="status">{test.melding} ({test.ms} ms)</p>
        : <p role="alert" className={styles.fout}>{test.melding}{test.code !== null && ` (code ${test.code})`}</p>)}
    </form>
  )
}

function aantalStappen(maximum: number) {
  let stappen = 1
  for (let n = 1; n < maximum && stappen < 8; n *= 2) stappen++
  return stappen
}

function Snelheidstest({ recenteNzbs, maximum, gebruik }: { recenteNzbs: RecenteNzb[]; maximum: number; gebruik: (aantal: number) => void }) {
  const [nzbId, zetNzbId] = useState(recenteNzbs[0]?.id ?? '')
  const meting = useMutation({ mutationFn: verbindingenApi.snelheidstest })
  const gelukte = (meting.data ?? []).filter(r => !r.fout && Number.isFinite(r.mBps) && r.mBps >= 0)
  const snelste = gelukte.reduce<SnelheidMeting | null>((beste, rij) => !beste || rij.mBps > beste.mBps ? rij : beste, null)
  const advies = snelste ? [...gelukte].sort((a, b) => a.verbindingen - b.verbindingen).find(r => r.mBps >= snelste.mBps * 0.95) : null
  const balkMaximum = Math.max(0, ...gelukte.map(r => r.mBps))

  return (
    <section className={styles.snelheid} aria-labelledby="snelheidstitel">
      <h3 id="snelheidstitel">Snelheidstest</h3>
      <p>Gebruikt een NZB om echte stukken op te halen.</p>
      {recenteNzbs.length > 0 ? <>
        <label htmlFor="snelheid-nzb">NZB</label>
        <select id="snelheid-nzb" value={nzbId} onChange={e => { zetNzbId(e.target.value); meting.reset() }}>
          {recenteNzbs.map(n => <option key={n.id} value={n.id}>{n.naam}</option>)}
        </select>
        <button type="button" onClick={() => meting.mutate(nzbId)} disabled={!nzbId || meting.isPending}>
          {meting.isPending ? `Bezig… (± ${aantalStappen(maximum)} × 5 s)` : 'Meten'}
        </button>
      </> : <p>Open eerst een NZB met de knop bovenaan.</p>}
      {meting.isError && <p role="alert" className={styles.fout}>{meting.error.message}</p>}
      {meting.data && <>
        <table className={styles.metingen}>
          <thead><tr><th>Verbindingen</th><th>MB/s</th><th>Segmenten</th><th>Resultaat</th><th>Instellen</th></tr></thead>
          <tbody>{meting.data.map(r => <tr key={r.verbindingen} className={r === snelste ? styles.snelste : undefined}>
            <td>{r.verbindingen}</td>
            <td>{r.fout ? '—' : r.mBps.toFixed(2)}{!r.fout && <div className={styles.balk}><span style={{ width: `${balkMaximum ? Math.max(2, r.mBps / balkMaximum * 100) : 0}%` }} /></div>}</td>
            <td>{r.segmenten}</td>
            <td>{r.fout || (r === snelste ? 'Snelste' : '')}</td>
            <td><button type="button" onClick={() => gebruik(r.verbindingen)} disabled={Boolean(r.fout)}>Gebruik {r.verbindingen}</button></td>
          </tr>)}</tbody>
        </table>
        {advies && <p role="status">Advies: {advies.verbindingen} {advies.verbindingen === 1 ? 'verbinding' : 'verbindingen'}</p>}
      </>}
    </section>
  )
}
