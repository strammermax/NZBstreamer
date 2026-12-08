import { useRef, useState, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiFout, api } from '../../../api/client'
import type { PluginInstelling, PluginManifest, PluginStatus } from '../../../api/typen'
import styles from '../instellingen/Instellingen.module.css'
import ComponentCard from '@/components/ComponentCard'
import { Alert, Badge, Button, Form, Modal, Table } from 'react-bootstrap'
import TmdbSleutel from '@/views/wensen/TmdbSleutel'

function Paneel({ titel, children }: { titel: string; children: ReactNode }) {
  return <ComponentCard title={<h2>{titel}</h2>} toolbox zonderSluiten><div className="panel-content">{children}</div></ComponentCard>
}

const Teken = ({ naam }: { naam: string }) => <svg className={`sa-icon me-2 ${styles.icoon}`} aria-hidden="true"><use href={`/icons/sprite.svg#${naam}`}></use></svg>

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

  const gekozen = id ? plugins.data?.find(plugin => plugin.id === id) : undefined
  const tabKlasse = (actief: boolean) => `nav-link d-flex align-items-center text-body ${actief ? 'active' : ''}`
  const badge = (status?: PluginStatus) => <Badge bg={status?.draait ? 'success' : status?.ingeschakeld ? 'danger' : 'secondary'}>{statusTekst(status)}</Badge>

  return (
    <main className={styles.scherm}>
      <ComponentCard title={<h2>Plugins <span className="fw-300"><i>{id ? gekozen?.naam ?? id : 'Overzicht en beheer'}</i></span></h2>} toolbox zonderSluiten>
        <div className="panel-content">
          <nav aria-label="Plugins" className="nav nav-tabs">
            <a className={tabKlasse(!id)} aria-current={!id ? 'page' : undefined} href="#/plugins"><Teken naam="grid" />Overzicht</a>
            {plugins.data?.map(plugin => <a key={plugin.id} className={tabKlasse(id === plugin.id)} aria-current={id === plugin.id ? 'page' : undefined} href={`#/plugins/${encodeURIComponent(plugin.id)}`}><Teken naam="package" />{plugin.naam}</a>)}
          </nav>
          <div className="border border-top-0 rounded-bottom p-3">
            <div className={`alert alert-success border-0 border-start border-4 border-success bg-success bg-opacity-10 text-body ${styles.intro}`}>
              <p className="mb-1">{id ? gekozen?.omschrijving ?? 'Instellingen van deze plugin.' : 'Hier installeer, zet je aan of uit en verwijder je plugins. Elke plugin heeft een eigen tabblad met instellingen.'}</p>
              <p className="mb-0"><strong>Waarom:</strong> met plugins voeg je alleen de koppelingen en extra functies toe die je zelf gebruikt.</p>
            </div>
            <p className="text-muted small" role={server.isError ? 'alert' : 'status'}>
              {server.isPending ? 'Serverstatus laden…' : server.isError ? 'Server niet bereikbaar' : `Server: versie ${server.data.versie}`}
            </p>
            {beheerMelding && <Alert variant="success" role="status">{beheerMelding}</Alert>}
            {plugins.isPending && <p role="status">Plugins laden…</p>}
            {plugins.isError && <Alert variant="danger">De pluginlijst kon niet worden geladen.</Alert>}
            {statusWijzigen.isError && <Alert variant="danger">{statusWijzigen.error.message || 'Pluginstatus wijzigen is mislukt.'}</Alert>}
            {id && plugins.data && !gekozen && <Alert variant="warning">Deze plugin is niet geïnstalleerd.</Alert>}

            {!id && <>
              {plugins.data && <Paneel titel="Geïnstalleerde plugins">
                {plugins.data.length === 0 ? <p className="mb-0">Nog geen plugins. Installeer er hieronder een.</p> : <Table hover responsive className="align-middle mb-0">
                  <thead><tr><th>Naam</th><th>Versie</th><th>Status</th><th><span className="visually-hidden">Acties</span></th></tr></thead>
                  <tbody>{plugins.data.map(plugin => <tr key={plugin.id}>
                    <td><a href={`#/plugins/${encodeURIComponent(plugin.id)}`}>{plugin.naam}</a><div className="small text-muted">{plugin.omschrijving}</div></td>
                    <td>{plugin.versie}</td>
                    <td>{badge(statusPerId.get(plugin.id))}</td>
                    <td className="text-end"><Button size="sm" variant="outline-primary" href={`#/plugins/${encodeURIComponent(plugin.id)}`}>Instellen</Button></td>
                  </tr>)}</tbody>
                </Table>}
              </Paneel>}
              <PluginBeheer />
            </>}

            {gekozen && <div className={styles.kolommen}>
              <Paneel titel="Plugin">
                <p>{badge(statusPerId.get(gekozen.id))} <span className="text-muted ms-2">Versie {gekozen.versie}</span></p>
                {gekozen.gebeurtenissen && gekozen.gebeurtenissen.length > 0 && <p aria-label={`Gebeurtenissen voor ${gekozen.naam}`}>{gekozen.gebeurtenissen.map(g => <Badge key={g} bg="secondary" className="me-1">{g}</Badge>)}</p>}
                <div className="d-flex flex-wrap gap-2">
                  <Button variant="outline-primary" disabled={!statusPerId.get(gekozen.id) || statusWijzigen.isPending} onClick={() => statusWijzigen.mutate({ id: gekozen.id, aan: !statusPerId.get(gekozen.id)?.ingeschakeld })}>{statusPerId.get(gekozen.id)?.ingeschakeld ? 'Uitschakelen' : 'Inschakelen'}</Button>
                  <Button variant="outline-danger" onClick={() => { verwijderen.reset(); zetTeVerwijderen(gekozen) }}>Verwijderen</Button>
                </div>
              </Paneel>
              {gekozen.instellingen && gekozen.instellingen.length > 0 && <Paneel titel="Instellingen"><PluginFormulier key={gekozen.id} plugin={gekozen} /></Paneel>}
              {gekozen.id === 'wensenlijst' && <Paneel titel="TMDB en cijfers"><TmdbSleutel /></Paneel>}
            </div>}
          </div>
        </div>
      </ComponentCard>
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
  return <form className={styles.velden} onSubmit={e => { e.preventDefault(); if (gewijzigd) opslaan.mutate(wijzigingen) }}>
    {plugin.instellingen?.map(instelling => <PluginVeld key={instelling.sleutel} instelling={instelling}
      waarde={Object.hasOwn(wijzigingen, instelling.sleutel) ? wijzigingen[instelling.sleutel] : basis[instelling.sleutel] ?? instelling.standaard ?? ''}
      gewijzigd={Object.hasOwn(wijzigingen, instelling.sleutel)}
      geheimIngesteld={geheimen[instelling.sleutel] === true}
      fout={fouten[instelling.sleutel]}
      onChange={waarde => wijzig(instelling.sleutel, waarde)}
      onWissen={() => wijzig(instelling.sleutel, '', true)}
      onStandaard={() => wijzig(instelling.sleutel, Object.hasOwn(basis, instelling.sleutel) && !Object.is(basis[instelling.sleutel], instelling.standaard) ? null : instelling.standaard)} />)}
    <div><Button type="submit" disabled={!gewijzigd || opslaan.isPending}>{opslaan.isPending ? 'Opslaan…' : 'Opslaan'}</Button></div>
    {melding && <Alert variant={opslaan.isError ? 'danger' : 'success'} role={opslaan.isError ? 'alert' : 'status'} className="mb-0">{melding}</Alert>}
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
  const aria = { 'aria-invalid': Boolean(fout), 'aria-describedby': ariaDescribedBy }
  let veld
  if (instelling.soort === 'aan') {
    veld = <Form.Check type="switch" id={id} checked={Boolean(waarde)} {...aria} onChange={e => onChange(e.target.checked)} />
  } else if (instelling.soort === 'keuze') {
    veld = <Form.Select id={id} value={String(waarde)} {...aria} onChange={e => onChange(e.target.value)}>
      {(instelling.keuzes ?? []).map(keuze => <option key={keuze} value={keuze}>{keuze}</option>)}
    </Form.Select>
  } else if (instelling.soort === 'geheim') {
    veld = <div className="input-group">
      <Form.Control id={id} type="password" autoComplete="new-password" placeholder={geheimIngesteld && !gewijzigd ? 'Ingevuld' : undefined} value={String(waarde ?? '')} {...aria} onChange={e => onChange(e.target.value)} />
      {geheimIngesteld && <Button variant="outline-danger" onClick={onWissen}>Wissen</Button>}
    </div>
  } else {
    veld = <Form.Control id={id} type={instelling.soort === 'getal' ? 'number' : 'text'} value={String(waarde ?? '')}
      min={instelling.soort === 'getal' ? instelling.min ?? undefined : undefined}
      max={instelling.soort === 'getal' ? instelling.max ?? undefined : undefined}
      {...aria}
      onChange={e => onChange(instelling.soort === 'getal' ? e.target.value === '' ? '' : Number(e.target.value) : e.target.value)} />
  }

  return <div>
    <div className="d-flex justify-content-between align-items-baseline">
      <Form.Label htmlFor={id}>{instelling.label}</Form.Label>
      {instelling.standaard != null && <Button variant="link" size="sm" className="p-0" onClick={onStandaard}>Standaard</Button>}
    </div>
    {veld}
    {instelling.uitleg && <Form.Text id={beschrijving} className="d-block">{instelling.uitleg}</Form.Text>}
    {fout && <small id={foutId} className="d-block text-danger" role="alert">{fout}</small>}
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
  return <section aria-label="Pluginbeheer">
    {melding && <Alert variant={meldingIsFout ? 'danger' : 'success'} role={meldingIsFout ? 'alert' : 'status'}>{melding}</Alert>}
    <div className={styles.kolommen}>
      <Paneel titel="Plugin installeren">
        <Form.Label htmlFor="plugin-zip">{installeren.isPending ? 'Installeren…' : 'Zipbestand van de plugin'}</Form.Label>
        <input ref={invoer} id="plugin-zip" className="form-control" type="file" accept=".zip,application/zip" aria-label="Plugin-zipbestand kiezen" disabled={installeren.isPending} onChange={e => selecteerZip(e.target.files?.[0])} />
        <Form.Text>Bestaat de plugin al, dan wordt hij bijgewerkt. De instellingen blijven staan.</Form.Text>
      </Paneel>
      <Paneel titel="Instellingen exporteren">
        <form className={styles.velden} onSubmit={e => { e.preventDefault(); if (exportGeldig) { installeren.reset(); importeren.reset(); zetMelding(''); zetMeldingIsFout(false); exporteren.mutate(wachtwoord) } }}>
          <div><Form.Label htmlFor="plugin-export-wachtwoord">Wachtwoord (minimaal 8 tekens)</Form.Label>
            <Form.Control id="plugin-export-wachtwoord" type="password" autoComplete="new-password" value={wachtwoord} onChange={e => zetWachtwoord(e.target.value)} /></div>
          <div><Form.Label htmlFor="plugin-export-herhaal">Herhaal wachtwoord</Form.Label>
            <Form.Control id="plugin-export-herhaal" type="password" autoComplete="new-password" value={herhaal} onChange={e => zetHerhaal(e.target.value)} /></div>
          <div><Button type="submit" disabled={!exportGeldig || exporteren.isPending}>{exporteren.isPending ? 'Exporteren…' : 'Instellingen exporteren'}</Button></div>
        </form>
      </Paneel>
      <Paneel titel="Instellingen importeren">
        <form className={styles.velden} onSubmit={e => { e.preventDefault(); if (bestand && importGeldig) { installeren.reset(); exporteren.reset(); zetMelding(''); zetMeldingIsFout(false); importeren.mutate({ file: bestand, pass: importWachtwoord }) } }}>
          <div><Form.Label htmlFor="plugin-import-bestand">Exportbestand</Form.Label>
            <input ref={importInvoer} id="plugin-import-bestand" className="form-control" type="file" accept=".nzbsp" onChange={e => zetBestand(e.target.files?.[0] ?? null)} /></div>
          <div><Form.Label htmlFor="plugin-import-wachtwoord">Wachtwoord</Form.Label>
            <Form.Control id="plugin-import-wachtwoord" type="password" autoComplete="new-password" value={importWachtwoord} onChange={e => zetImportWachtwoord(e.target.value)} /></div>
          <div><Button type="submit" disabled={!importGeldig || importeren.isPending}>{importeren.isPending ? 'Importeren…' : 'Importeren'}</Button></div>
        </form>
      </Paneel>
    </div>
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
  return <Modal show onHide={annuleren} centered>
    <Modal.Header closeButton><Modal.Title>Plugin verwijderen</Modal.Title></Modal.Header>
    <Modal.Body>
      <p>Weet je zeker dat je {plugin.naam} wilt verwijderen?</p>
      <Form.Check type="checkbox" id="plugin-gegevens-wissen" label="Ook instellingen en gegevens wissen" checked={gegevens} onChange={e => zetGegevens(e.target.checked)} />
      {fout && <Alert variant="danger" className="mt-3 mb-0">{fout}</Alert>}
    </Modal.Body>
    <Modal.Footer>
      <Button variant="secondary" onClick={annuleren} disabled={bezig}>Annuleren</Button>
      <Button variant="danger" onClick={() => bevestigen(gegevens)} disabled={bezig}>{bezig ? 'Verwijderen…' : 'Plugin verwijderen'}</Button>
    </Modal.Footer>
  </Modal>
}
