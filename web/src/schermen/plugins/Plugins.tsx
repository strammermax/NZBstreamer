import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiFout, api } from '../../api/client'
import type { PluginInstelling, PluginManifest, PluginStatus } from '../../api/typen'
import styles from './Plugins.module.css'
import { useDialoogFocus } from '../../onderdelen/useDialoogFocus'

// Met een id (gekozen in het menu links) alleen die plugin; zonder id het beheer en alle plugins.
export function Plugins({ id }: { id?: string } = {}) {
  const cache = useQueryClient()
  const [teVerwijderen, zetTeVerwijderen] = useState<PluginManifest | null>(null)
  const [beheerMelding, zetBeheerMelding] = useState('')
  const server = useQuery({ queryKey: ['gezondheid'], queryFn: api.gezondheid, retry: false, refetchOnWindowFocus: false })
  const plugins = useQuery({ queryKey: ['plugins'], queryFn: api.plugins, retry: false, refetchOnWindowFocus: false })
  const statussen = useQuery({ queryKey: ['plugin-status'], queryFn: api.pluginStatus, retry: false, refetchInterval: 10_000, refetchOnWindowFocus: false })
  const verwijderen = useMutation({
    mutationFn: ({ plugin, gegevens }: { plugin: PluginManifest; gegevens: boolean }) => api.pluginVerwijderen(plugin.id, gegevens),
    onSuccess: async (_data, { plugin }) => { zetBeheerMelding(`${plugin.naam} verwijderd.`); zetTeVerwijderen(null); await Promise.all([cache.invalidateQueries({ queryKey: ['plugins'] }), cache.invalidateQueries({ queryKey: ['plugin-status'] })]) },
  })
  const statusWijzigen = useMutation({
    mutationFn: ({ id, aan }: { id: string; aan: boolean }) => api.pluginStatusInstellen(id, aan),
    onSuccess: async () => { await cache.invalidateQueries({ queryKey: ['plugin-status'] }) },
  })
  const statusPerId = new Map((statussen.data ?? []).map(status => [status.id, status]))

  const getoond = (plugins.data ?? []).filter(plugin => !id || plugin.id === id)

  return (
    <main className={styles.scherm}>
      <h2>{id ? getoond[0]?.naam ?? 'Plugin' : 'Plugins'}</h2>
      <p className={styles.server} role={server.isError ? 'alert' : 'status'}>
        {server.isPending ? 'Serverstatus laden…' : server.isError ? 'Server niet bereikbaar' : `Server: versie ${server.data.versie}`}
      </p>
      {!id && <PluginBeheer />}
      {id && plugins.data && getoond.length === 0 && <p role="alert">Deze plugin is niet geïnstalleerd.</p>}
      {beheerMelding && <p role="status">{beheerMelding}</p>}
      {plugins.isPending && <p role="status">Plugins laden…</p>}
      {plugins.isError && <p role="alert">De pluginlijst kon niet worden geladen.</p>}
      {!id && plugins.data?.length === 0 && <p className={styles.leeg}>
        Nog geen plugins. Zet een map met <code>plugin.json</code> in <code>data/plugins/</code>. Lees de <a href="docs/plugins.md">uitleg over plugins</a>.
      </p>}
      {getoond.length > 0 && <ul className={styles.lijst}>
        {getoond.map(plugin => <PluginKaart key={plugin.id} plugin={plugin} status={statusPerId.get(plugin.id)} statusBezig={statusWijzigen.isPending} onStatus={aan => statusWijzigen.mutate({ id: plugin.id, aan })} onVerwijderen={() => { verwijderen.reset(); zetTeVerwijderen(plugin) }} />)}
      </ul>}
      {statusWijzigen.isError && <p role="alert">{statusWijzigen.error.message || 'Pluginstatus wijzigen is mislukt.'}</p>}
      {verwijderen.isError && !teVerwijderen && <p role="alert">{verwijderen.error.message}</p>}
      {teVerwijderen && <PluginVerwijderDialoog plugin={teVerwijderen} bezig={verwijderen.isPending} fout={verwijderen.isError ? verwijderen.error.message : undefined}
        annuleren={() => { if (!verwijderen.isPending) zetTeVerwijderen(null) }} bevestigen={gegevens => verwijderen.mutate({ plugin: teVerwijderen, gegevens })} />}
    </main>
  )
}

function statusTekst(status?: PluginStatus) {
  if (!status) return 'Status onbekend'
  if (!status.ingeschakeld) return 'Uitgeschakeld'
  if (!status.draait) return status.fout ? `Gestopt: ${status.fout}` : 'Gestopt'
  return status.herstarts > 0 ? `Draait · herstart ${status.herstarts} keer` : 'Draait'
}

function PluginKaart({ plugin, status, statusBezig, onStatus, onVerwijderen }: { plugin: PluginManifest; status?: PluginStatus; statusBezig: boolean; onStatus: (aan: boolean) => void; onVerwijderen: () => void }) {
  return <li className={styles.plugin}>
    <div className={styles.kop}>
      <h3>{plugin.naam}</h3>
      <span>Versie {plugin.versie}</span>
    </div>
    <p className={`${styles.status} ${status?.draait ? styles.actief : styles.inactief}`} role="status">{statusTekst(status)}</p>
    {plugin.omschrijving && <p>{plugin.omschrijving}</p>}
    {plugin.gebeurtenissen && plugin.gebeurtenissen.length > 0 && <ul className={styles.labels} aria-label={`Gebeurtenissen voor ${plugin.naam}`}>
      {plugin.gebeurtenissen.map(gebeurtenis => <li key={gebeurtenis}>{gebeurtenis}</li>)}
    </ul>}
    {plugin.instellingen && plugin.instellingen.length > 0 && <PluginFormulier plugin={plugin} />}
    <button type="button" onClick={() => onStatus(!status?.ingeschakeld)} disabled={!status || statusBezig}>{status?.ingeschakeld ? 'Uitschakelen' : 'Inschakelen'}</button>
    <button type="button" onClick={onVerwijderen}>Verwijderen</button>
  </li>
}

function PluginFormulier({ plugin }: { plugin: PluginManifest }) {
  const client = useQueryClient()
  const queryKey = ['plugin-instellingen', plugin.id]
  const instellingen = useQuery({ queryKey, queryFn: () => api.pluginInstellingen(plugin.id), retry: false })
  const [wijzigingen, setWijzigingen] = useState<Record<string, unknown>>({})
  const [fouten, setFouten] = useState<Record<string, string>>({})
  const [melding, setMelding] = useState('')
  const opslaan = useMutation({
    mutationFn: (waarden: Record<string, unknown>) => api.pluginInstellingenOpslaan(plugin.id, waarden),
    onSuccess: async () => {
      setWijzigingen({})
      setFouten({})
      setMelding('Instellingen opgeslagen.')
      await client.invalidateQueries({ queryKey })
    },
    onError: (fout) => {
      setMelding(fout instanceof ApiFout ? fout.message : 'Instellingen opslaan mislukt.')
      setFouten(fout instanceof ApiFout ? fout.fouten ?? {} : {})
    },
  })

  const basis = instellingen.data?.waarden ?? {}
  const geheimen = instellingen.data?.geheimen ?? {}
  const wijzig = (sleutel: string, waarde: unknown, explicietWissen = false) => {
    setWijzigingen(vorige => {
      const nieuw = { ...vorige }
      const schema = plugin.instellingen?.find(i => i.sleutel === sleutel)
      const oorspronkelijk = Object.hasOwn(basis, sleutel) ? basis[sleutel] : schema?.standaard
      if ((schema?.soort === 'geheim' && waarde === '' && !explicietWissen) || Object.is(waarde, oorspronkelijk)) delete nieuw[sleutel]
      else nieuw[sleutel] = waarde
      return nieuw
    })
    setFouten(vorige => { const nieuw = { ...vorige }; delete nieuw[sleutel]; return nieuw })
    setMelding('')
  }

  if (instellingen.isPending) return <p role="status">Instellingen laden…</p>
  if (instellingen.isError) return <p role="alert">Instellingen van {plugin.naam} konden niet worden geladen.</p>

  const gewijzigd = Object.keys(wijzigingen).length > 0
  return <form className={styles.formulier} onSubmit={e => { e.preventDefault(); if (gewijzigd) opslaan.mutate(wijzigingen) }}>
    <h4>Instellingen</h4>
    {plugin.instellingen?.map(instelling => <PluginVeld key={instelling.sleutel} instelling={instelling}
      waarde={Object.hasOwn(wijzigingen, instelling.sleutel) ? wijzigingen[instelling.sleutel] : basis[instelling.sleutel] ?? instelling.standaard ?? ''}
      gewijzigd={Object.hasOwn(wijzigingen, instelling.sleutel)}
      geheimIngesteld={geheimen[instelling.sleutel] === true}
      fout={fouten[instelling.sleutel]}
      onChange={waarde => wijzig(instelling.sleutel, waarde)}
      onWissen={() => wijzig(instelling.sleutel, '', true)}
      onStandaard={() => wijzig(instelling.sleutel, Object.hasOwn(basis, instelling.sleutel) && !Object.is(basis[instelling.sleutel], instelling.standaard) ? null : instelling.standaard)} />)}
    <button type="submit" disabled={!gewijzigd || opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</button>
    {melding && <p role={opslaan.isError ? 'alert' : 'status'}>{melding}</p>}
  </form>
}

function PluginVeld({ instelling, waarde, gewijzigd, geheimIngesteld, fout, onChange, onWissen, onStandaard }: {
  instelling: PluginInstelling
  waarde: unknown
  gewijzigd: boolean
  geheimIngesteld: boolean
  fout?: string
  onChange: (waarde: unknown) => void
  onWissen: () => void
  onStandaard: () => void
}) {
  const id = `plugin-${instelling.sleutel}`
  const foutId = `${id}-fout`
  const beschrijving = instelling.uitleg ? `${id}-uitleg` : undefined
  const ariaDescribedBy = [beschrijving, fout ? foutId : undefined].filter(Boolean).join(' ') || undefined
  const label = <label htmlFor={id}>{instelling.label}</label>
  let veld
  if (instelling.soort === 'aan') {
    veld = <input id={id} type="checkbox" checked={Boolean(waarde)} aria-invalid={Boolean(fout)} aria-describedby={ariaDescribedBy} onChange={e => onChange(e.target.checked)} />
  } else if (instelling.soort === 'keuze') {
    veld = <select id={id} value={String(waarde)} aria-invalid={Boolean(fout)} aria-describedby={ariaDescribedBy} onChange={e => onChange(e.target.value)}>
      {(instelling.keuzes ?? []).map(keuze => <option key={keuze} value={keuze}>{keuze}</option>)}
    </select>
  } else if (instelling.soort === 'geheim') {
    veld = <>
      <input id={id} type="password" autoComplete="new-password" value={String(waarde ?? '')} aria-invalid={Boolean(fout)} aria-describedby={ariaDescribedBy} onChange={e => onChange(e.target.value)} />
      {geheimIngesteld && !gewijzigd && <span className={styles.geheimStatus}>Ingevuld</span>}
      {geheimIngesteld && <button type="button" onClick={onWissen}>Wissen</button>}
    </>
  } else {
    veld = <input id={id} type={instelling.soort === 'getal' ? 'number' : 'text'} value={String(waarde ?? '')}
      min={instelling.soort === 'getal' ? instelling.min ?? undefined : undefined}
      max={instelling.soort === 'getal' ? instelling.max ?? undefined : undefined}
      aria-invalid={Boolean(fout)} aria-describedby={ariaDescribedBy}
      onChange={e => onChange(instelling.soort === 'getal' ? e.target.value === '' ? '' : Number(e.target.value) : e.target.value)} />
  }

  return <div className={styles.veld}>
    {label}
    {veld}
    {instelling.uitleg && <small id={beschrijving}>{instelling.uitleg}</small>}
    {fout && <small id={foutId} className={styles.fout} role="alert">{fout}</small>}
    <button type="button" onClick={onStandaard}>Standaard</button>
  </div>
}

function lagereVersie(nieuw: string, oud: string) {
  const a = nieuw.match(/\d+/g)?.map(Number) ?? []
  const b = oud.match(/\d+/g)?.map(Number) ?? []
  for (let i = 0; i < Math.max(a.length, b.length); i++) {
    if ((a[i] ?? 0) !== (b[i] ?? 0)) return (a[i] ?? 0) < (b[i] ?? 0)
  }
  return false
}

function PluginBeheer() {
  const cache = useQueryClient()
  const invoer = useRef<HTMLInputElement>(null)
  const importInvoer = useRef<HTMLInputElement>(null)
  const [melding, zetMelding] = useState('')
  const [meldingIsFout, zetMeldingIsFout] = useState(false)
  const [wachtwoord, zetWachtwoord] = useState('')
  const [herhaal, zetHerhaal] = useState('')
  const [importWachtwoord, zetImportWachtwoord] = useState('')
  const [bestand, zetBestand] = useState<File | null>(null)
  const installeren = useMutation({
    mutationFn: api.pluginInstalleren,
    onSuccess: async ({ plugin, vorigeVersie }) => {
      zetMeldingIsFout(false)
      zetMelding(vorigeVersie === null
        ? `${plugin.naam} ${plugin.versie} geïnstalleerd.`
        : lagereVersie(plugin.versie, vorigeVersie)
          ? `${plugin.naam} teruggezet naar ${plugin.versie} (van ${vorigeVersie}).`
          : `${plugin.naam} bijgewerkt van ${vorigeVersie} naar ${plugin.versie}.`)
      if (invoer.current) invoer.current.value = ''
      await Promise.all([cache.invalidateQueries({ queryKey: ['plugins'] }), cache.invalidateQueries({ queryKey: ['plugin-status'] })])
    },
    onError: fout => { zetMeldingIsFout(true); zetMelding(fout instanceof Error ? fout.message : 'Plugin installeren mislukt.') },
  })
  const exporteren = useMutation({
    mutationFn: api.pluginExporteren,
    onSuccess: blob => {
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = 'nzbstreamer-plugins.nzbsp'
      link.click()
      URL.revokeObjectURL(url)
      zetMeldingIsFout(false)
      zetMelding('Plugininstellingen geëxporteerd.')
      zetWachtwoord(''); zetHerhaal('')
    },
    onError: fout => { zetMeldingIsFout(true); zetMelding(fout instanceof Error ? fout.message : 'Exporteren mislukt.') },
  })
  const importeren = useMutation({
    mutationFn: async ({ file, pass }: { file: File; pass: string }) => api.pluginImporteren({ wachtwoord: pass, bestand: await bestandNaarBase64(file) }),
    onSuccess: async ids => {
      zetMeldingIsFout(false)
      zetMelding(ids.length ? `Teruggezet: ${ids.join(', ')}.` : 'Er zijn geen plugins teruggezet.')
      zetImportWachtwoord(''); zetBestand(null)
      if (importInvoer.current) importInvoer.current.value = ''
      await Promise.all([cache.invalidateQueries({ queryKey: ['plugins'] }), cache.invalidateQueries({ queryKey: ['plugin-status'] })])
    },
    onError: fout => { zetMeldingIsFout(true); zetMelding(fout instanceof Error ? fout.message : 'Importeren mislukt.') },
  })

  const selecteerZip = (file?: File) => {
    installeren.reset()
    exporteren.reset()
    importeren.reset()
    zetMeldingIsFout(false)
    zetMelding('')
    if (!file) return
    if (!file.name.toLowerCase().endsWith('.zip')) { zetMeldingIsFout(true); zetMelding('Kies een .zip-bestand.'); if (invoer.current) invoer.current.value = ''; return }
    installeren.mutate(file)
  }
  const exportGeldig = wachtwoord.length >= 8 && wachtwoord === herhaal
  const importGeldig = Boolean(bestand && importWachtwoord.length > 0)
  return <section className={styles.beheer} aria-label="Pluginbeheer">
    <h3>Plugins beheren</h3>
    <label className={styles.bestandKnop}>
      {installeren.isPending ? 'Installeren…' : 'Plugin installeren'}
      <input ref={invoer} type="file" accept=".zip,application/zip" aria-label="Plugin-zipbestand kiezen" disabled={installeren.isPending} onChange={e => selecteerZip(e.target.files?.[0])} />
    </label>
    <form className={styles.exportForm} onSubmit={e => { e.preventDefault(); if (exportGeldig) { installeren.reset(); importeren.reset(); zetMelding(''); zetMeldingIsFout(false); exporteren.mutate(wachtwoord) } }}>
      <h4>Instellingen exporteren</h4>
      <label htmlFor="plugin-export-wachtwoord">Wachtwoord (minimaal 8 tekens)</label>
      <input id="plugin-export-wachtwoord" type="password" autoComplete="new-password" value={wachtwoord} onChange={e => zetWachtwoord(e.target.value)} />
      <label htmlFor="plugin-export-herhaal">Herhaal wachtwoord</label>
      <input id="plugin-export-herhaal" type="password" autoComplete="new-password" value={herhaal} onChange={e => zetHerhaal(e.target.value)} />
      <button type="submit" disabled={!exportGeldig || exporteren.isPending}>{exporteren.isPending ? 'Exporteren…' : 'Instellingen exporteren'}</button>
    </form>
    <form className={styles.exportForm} onSubmit={e => { e.preventDefault(); if (bestand && importGeldig) { installeren.reset(); exporteren.reset(); zetMelding(''); zetMeldingIsFout(false); importeren.mutate({ file: bestand, pass: importWachtwoord }) } }}>
      <h4>Instellingen importeren</h4>
      <label htmlFor="plugin-import-bestand">Exportbestand</label>
      <input ref={importInvoer} id="plugin-import-bestand" type="file" accept=".nzbsp" onChange={e => zetBestand(e.target.files?.[0] ?? null)} />
      <label htmlFor="plugin-import-wachtwoord">Wachtwoord</label>
      <input id="plugin-import-wachtwoord" type="password" autoComplete="new-password" value={importWachtwoord} onChange={e => zetImportWachtwoord(e.target.value)} />
      <button type="submit" disabled={!importGeldig || importeren.isPending}>{importeren.isPending ? 'Importeren…' : 'Importeren'}</button>
    </form>
    {melding && <p role={meldingIsFout ? 'alert' : 'status'}>{melding}</p>}
  </section>
}

function bestandNaarBase64(bestand: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const lezer = new FileReader()
    lezer.onerror = () => reject(new Error('Het exportbestand kon niet worden gelezen.'))
    lezer.onload = () => {
      const resultaat = String(lezer.result ?? '')
      const komma = resultaat.indexOf(',')
      if (komma < 0) reject(new Error('Het exportbestand heeft geen geldige inhoud.'))
      else resolve(resultaat.slice(komma + 1))
    }
    lezer.readAsDataURL(bestand)
  })
}

function PluginVerwijderDialoog({ plugin, bezig, fout, annuleren, bevestigen }: {
  plugin: PluginManifest
  bezig: boolean
  fout?: string
  annuleren: () => void
  bevestigen: (gegevens: boolean) => void
}) {
  const [gegevens, zetGegevens] = useState(false)
  const dialoog = useRef<HTMLElement | null>(null)
  useDialoogFocus(dialoog, annuleren)
  return <div className={styles.dialoogAchtergrond}>
    <section ref={dialoog} className={styles.dialoog} role="dialog" aria-modal="true" aria-labelledby="plugin-verwijderen-titel" tabIndex={-1}>
      <h3 id="plugin-verwijderen-titel">Plugin verwijderen</h3>
      <p>Weet je zeker dat je {plugin.naam} wilt verwijderen?</p>
      <label><input type="checkbox" checked={gegevens} onChange={e => zetGegevens(e.target.checked)} /> Ook instellingen en gegevens wissen</label>
      {fout && <p role="alert">{fout}</p>}
      <div><button type="button" onClick={annuleren} disabled={bezig}>Annuleren</button> <button type="button" onClick={() => bevestigen(gegevens)} disabled={bezig}>{bezig ? 'Verwijderen…' : 'Plugin verwijderen'}</button></div>
    </section>
  </div>
}
