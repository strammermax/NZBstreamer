import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiFout, api } from '../../api/client'
import type { PluginInstelling, PluginManifest, PluginStatus } from '../../api/typen'
import styles from './Plugins.module.css'

export function Plugins() {
  const server = useQuery({ queryKey: ['gezondheid'], queryFn: api.gezondheid, retry: false, refetchOnWindowFocus: false })
  const plugins = useQuery({ queryKey: ['plugins'], queryFn: api.plugins, retry: false, refetchOnWindowFocus: false })
  const statussen = useQuery({ queryKey: ['plugin-status'], queryFn: api.pluginStatus, retry: false, refetchInterval: 10_000, refetchOnWindowFocus: false })
  const statusPerId = new Map((statussen.data ?? []).map(status => [status.id, status]))

  return (
    <main className={styles.scherm}>
      <h2>Plugins</h2>
      <p className={styles.server} role={server.isError ? 'alert' : 'status'}>
        {server.isPending ? 'Serverstatus laden…' : server.isError ? 'Server niet bereikbaar' : `Server: versie ${server.data.versie}`}
      </p>
      {plugins.isPending && <p role="status">Plugins laden…</p>}
      {plugins.isError && <p role="alert">De pluginlijst kon niet worden geladen.</p>}
      {plugins.data?.length === 0 && <p className={styles.leeg}>
        Nog geen plugins. Zet een map met <code>plugin.json</code> in <code>data/plugins/</code>. Lees de <a href="docs/plugins.md">uitleg over plugins</a>.
      </p>}
      {plugins.data && plugins.data.length > 0 && <ul className={styles.lijst}>
        {plugins.data.map(plugin => <PluginKaart key={plugin.id} plugin={plugin} status={statusPerId.get(plugin.id)} />)}
      </ul>}
    </main>
  )
}

function statusTekst(status?: PluginStatus) {
  if (!status) return 'Status onbekend'
  if (!status.draait) return status.fout ? `Gestopt: ${status.fout}` : 'Gestopt'
  return status.herstarts > 0 ? `Draait · herstart ${status.herstarts} keer` : 'Draait'
}

function PluginKaart({ plugin, status }: { plugin: PluginManifest; status?: PluginStatus }) {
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
