import { useEffect, useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { api, haal } from '@/api/client'
import type { AchtergrondInstellingen, PluginManifest, PluginWaarden } from '@/api/typen'
import { verbindingenApi, type VerbindingenWijziging } from '@/api/verbindingen'
import { aanmelden, eersteAccount, type Aanmelding } from '@/onderdelen/aanmelding'
import ServerMapKiezer from '@/onderdelen/ServerMapKiezer'

const InstallatieWizard = () => {
  const cache = useQueryClient()
  const [stap, zetStap] = useState(() => Math.min(6, Math.max(0, Number(sessionStorage.getItem('nzbstreamer-wizard-step')) || 0)))
  const [modus, zetModus] = useState<'een' | 'meerdere'>(() => sessionStorage.getItem('nzbstreamer-wizard-modus') === 'meerdere' ? 'meerdere' : 'een')
  const [naam, zetNaam] = useState('')
  const [wachtwoord, zetWachtwoord] = useState('')
  const [code, zetCode] = useState('')
  const [host, zetHost] = useState('')
  const [poort, zetPoort] = useState(563)
  const [ssl, zetSsl] = useState(true)
  const [gebruiker, zetGebruiker] = useState('')
  const [newsWachtwoord, zetNewsWachtwoord] = useState('')
  const [verbindingen, zetVerbindingen] = useState(8)
  const [dagen, zetDagen] = useState('30')
  const [achtergrond, zetAchtergrond] = useState<AchtergrondInstellingen>({ periodeDagen: 30, afbeeldingen: false, beschrijvingen: false, reacties: false, syncMinuten: 5 })
  const [achtergrondGereed, zetAchtergrondGereed] = useState(false)
  const [tmdb, zetTmdb] = useState('')
  const [mdbListSleutel, zetMdbListSleutel] = useState('')
  const [tmdbTestOk, zetTmdbTestOk] = useState(false)
  const [mdbListTestOk, zetMdbListTestOk] = useState(false)
  const [sabUrl, zetSabUrl] = useState('')
  const [sabSleutel, zetSabSleutel] = useState('')
  const [downloadMap, zetDownloadMap] = useState('')
  const [sabTestOk, zetSabTestOk] = useState(false)
  const [pluginPakketten, zetPluginPakketten] = useState<File[]>([])
  const [pluginLijst, zetPluginLijst] = useState<PluginManifest[]>([])
  const [pluginInstellingen, zetPluginInstellingen] = useState<Record<string, PluginWaarden>>({})
  const [pluginWijzigingen, zetPluginWijzigingen] = useState<Record<string, Record<string, unknown>>>({})
  const [pluginLaden, zetPluginLaden] = useState(false)
  const [pluginGereed, zetPluginGereed] = useState(false)
  const [melding, zetMelding] = useState('')
  const [bezig, zetBezig] = useState(false)
  const [testOk, zetTestOk] = useState(false)
  const [adminGemaakt, zetAdminGemaakt] = useState(false)

  useEffect(() => { sessionStorage.setItem('nzbstreamer-wizard-step', String(stap)) }, [stap])
  useEffect(() => { sessionStorage.setItem('nzbstreamer-wizard-modus', modus) }, [modus])
  useEffect(() => {
    void haal<AchtergrondInstellingen>('/api/instellingen/achtergrond').then(instellingen => {
      zetAchtergrond(instellingen)
      zetDagen(instellingen.periodeDagen === null ? '' : String(instellingen.periodeDagen))
    }).catch(() => undefined).finally(() => zetAchtergrondGereed(true))
  }, [])
  const laadPluginInstellingen = async () => {
    zetPluginLaden(true)
    try {
      const plugins = await api.plugins()
      const waarden = await Promise.all(plugins.map(async plugin => [plugin.id, await api.pluginInstellingen(plugin.id)] as const))
      zetPluginLijst(plugins)
      zetPluginInstellingen(Object.fromEntries(waarden))
      zetPluginWijzigingen({})
      zetPluginGereed(true)
    } finally { zetPluginLaden(false) }
  }
  useEffect(() => {
    if (stap === 5 && !pluginGereed && !pluginLaden) void laadPluginInstellingen().catch(fout => zetMelding(fout instanceof Error ? fout.message : 'Plugininstellingen laden is mislukt.'))
  }, [stap, pluginGereed, pluginLaden])
  useEffect(() => {
    void haal<{ nodig: boolean; accountsAan: boolean; heeftGebruikers: boolean }>('/api/instellen/status').then(status => {
      if (status.accountsAan) { zetModus('meerdere'); zetAdminGemaakt(true) }
      else if (status.heeftGebruikers) { zetModus('meerdere') }
    }).catch(() => undefined)
  }, [])

  const bewaarSpots = () => haal<void>('/api/instellingen/achtergrond', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...achtergrond, periodeDagen: dagen.trim() ? Math.max(1, Number(dagen)) : null }) })

  const afronden = async () => {
    zetBezig(true)
    try {
      await haal<void>('/api/instellen/voltooien', { method: 'POST' })
      sessionStorage.removeItem('nzbstreamer-wizard-step')
      sessionStorage.removeItem('nzbstreamer-wizard-modus')
      cache.setQueryData(['installatie-status'], { nodig: false, accountsAan: modus === 'meerdere' })
      window.location.hash = '#/'
    } catch (fout) { zetMelding(fout instanceof Error ? fout.message : 'Afronden is mislukt.') }
    finally { zetBezig(false) }
  }

  const verder = async () => {
    zetMelding('')
    zetBezig(true)
    try {
      if (stap === 1 && modus === 'meerdere' && !adminGemaakt) {
        const status = await haal<{ heeftGebruikers: boolean }>('/api/instellen/status')
        let sessie: Aanmelding
        if (status.heeftGebruikers) sessie = await api.accountModusWijzigen({ modus: 'meerdere', naam: naam.trim(), wachtwoord })
        else {
          await eersteAccount(naam.trim(), wachtwoord, code || undefined)
          sessie = await aanmelden(naam.trim(), wachtwoord)
        }
        cache.setQueryData(['aanmelding'], sessie)
        zetAdminGemaakt(true)
        zetWachtwoord('')
        zetCode('')
      }
      if (stap === 2) {
        if (!host.trim()) { zetStap(3); return }
        if (host.trim() && !testOk) throw new Error('Test eerst de nieuwsserver.')
        const waarden: VerbindingenWijziging = { host: host.trim(), poort, ssl, gebruiker: gebruiker.trim() || null, wachtwoord: newsWachtwoord || null, maxVerbindingen: verbindingen, syncVerbindingen: Math.min(2, verbindingen - 1), retentieJaren: null }
        await verbindingenApi.opslaan(waarden)
        zetNewsWachtwoord('')
      }
      if (stap === 3) {
        if (tmdb.trim() && !tmdbTestOk) throw new Error('Test eerst de TMDB-sleutel of sla deze stap over.')
        if (mdbListSleutel.trim() && !mdbListTestOk) throw new Error('Test eerst de MDBList-sleutel of sla deze stap over.')
        await bewaarSpots()
        if (tmdb.trim() || mdbListSleutel.trim()) await haal<void>('/api/instellingen/metadata', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ aan: true, taal: 'nl-NL', sleutel: tmdb.trim() || null, cijferSleutel: mdbListSleutel.trim() || null }) })
        zetTmdb('')
        zetMdbListSleutel('')
      }
      if (stap === 4 && sabUrl.trim()) {
        if (!sabTestOk) throw new Error('Test eerst de SABnzbd-verbinding.')
      }
      if (stap === 4) {
        await haal<void>('/api/instellingen/downloadmap', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ map: downloadMap.trim() || null }) })
      }
      if (stap === 4 && sabUrl.trim()) {
        await haal<void>('/api/instellingen/sabnzbd', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ url: sabUrl.trim(), apiSleutel: sabSleutel || null, sleutelWissen: false, aan: true }) })
        zetSabSleutel('')
      }
      if (stap === 5 && pluginPakketten.length) {
        for (const pakket of pluginPakketten) {
          zetMelding(`${pakket.name} installeren…`)
          await api.pluginInstalleren(pakket)
        }
        zetPluginPakketten([])
        await laadPluginInstellingen()
        zetMelding('Plugins geïnstalleerd. Vul desgewenst hun instellingen in en kies Verder.')
        return
      }
      if (stap === 5) {
        for (const [id, waarden] of Object.entries(pluginWijzigingen)) {
          if (Object.keys(waarden).length) await api.pluginInstellingenOpslaan(id, waarden)
        }
      }
      zetStap(s => Math.min(s + 1, 6))
    } catch (fout) { zetMelding(fout instanceof Error ? fout.message : 'Opslaan is mislukt.') }
    finally { zetBezig(false) }
  }

  const test = async () => {
    zetMelding('')
    zetBezig(true)
    try {
      const antwoord = await verbindingenApi.test({ host: host.trim(), poort, ssl, gebruiker: gebruiker.trim() || null, wachtwoord: newsWachtwoord || null, maxVerbindingen: verbindingen, syncVerbindingen: Math.min(2, verbindingen - 1), retentieJaren: null })
      zetTestOk(antwoord.ok)
      zetMelding(antwoord.melding)
    } catch (fout) { zetTestOk(false); zetMelding(fout instanceof Error ? fout.message : 'Testen is mislukt.') }
    finally { zetBezig(false) }
  }

  const testSab = async () => {
    zetMelding('')
    zetBezig(true)
    try {
      await haal<{ melding: string }>('/api/instellingen/sabnzbd/test', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ url: sabUrl.trim(), apiSleutel: sabSleutel || null }) })
      zetSabTestOk(true)
      zetMelding('SABnzbd-verbinding geslaagd.')
    } catch (fout) { zetSabTestOk(false); zetMelding(fout instanceof Error ? fout.message : 'SABnzbd-test is mislukt.') }
    finally { zetBezig(false) }
  }

  const testMetaSleutel = async (soort: 'tmdb' | 'mdblist') => {
    zetMelding('')
    zetBezig(true)
    const waarde = soort === 'tmdb' ? tmdb.trim() : mdbListSleutel.trim()
    try {
      const pad = soort === 'tmdb' ? '/api/instellingen/metadata/test' : '/api/instellingen/metadata/cijfer-test'
      const antwoord = await haal<{ melding: string }>(pad, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ sleutel: waarde }) })
      if (soort === 'tmdb') zetTmdbTestOk(true); else zetMdbListTestOk(true)
      zetMelding(antwoord.melding)
    } catch (fout) {
      if (soort === 'tmdb') zetTmdbTestOk(false); else zetMdbListTestOk(false)
      zetMelding(fout instanceof Error ? fout.message : 'Sleuteltest is mislukt.')
    } finally { zetBezig(false) }
  }

  const overslaan = async () => {
    if (stap === 3) {
      zetBezig(true)
      zetMelding('')
      try {
        await bewaarSpots()
        zetStap(4)
      } catch (fout) { zetMelding(fout instanceof Error ? fout.message : 'Opslaan is mislukt.') }
      finally { zetBezig(false) }
      return
    }
    if (stap === 4) {
      zetBezig(true)
      zetMelding('')
      try {
        await haal<void>('/api/instellingen/downloadmap', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ map: downloadMap.trim() || null }) })
        zetStap(5)
      } catch (fout) { zetMelding(fout instanceof Error ? fout.message : 'Downloadmap opslaan is mislukt.') }
      finally { zetBezig(false) }
      return
    }
    zetStap(s => s + 1)
  }

  const velden = 'form-control mb-3'
  return <main className="container py-5 nzb-wizard" style={{ maxWidth: 820 }}>
    <div className="nzb-wizard-brand"><svg className="sa-icon" aria-hidden="true"><use href="/icons/sprite.svg#play-circle"></use></svg><span>NZBstreamer</span></div>
    <div className="nzb-wizard-card">
    <h1 className="h3">NZBstreamer instellen</h1>
    <p>Stap {stap + 1} van 7</p>
    <div className="nzb-wizard-progress" role="progressbar" aria-label="Voortgang installatie" aria-valuemin={1} aria-valuemax={7} aria-valuenow={stap + 1}>{Array.from({ length: 7 }, (_, index) => <span key={index} className={index <= stap ? 'actief' : ''} />)}</div>
    {melding && <div className="alert alert-info" role="status">{melding}</div>}
    {stap === 0 && <><h2 className="h5">Welkom</h2><p>We lopen samen de basisinstellingen door. Optionele stappen kun je leeg laten.</p></>}
    {stap === 1 && <><h2 className="h5">Eén of meerdere gebruikers</h2>
      <label className="form-label" htmlFor="wizard-modus">Wie gebruikt NZBstreamer?</label>
      <select id="wizard-modus" className={velden} value={modus} disabled={adminGemaakt} onChange={e => zetModus(e.target.value as 'een' | 'meerdere')}><option value="een">Eén gebruiker, alleen op deze computer</option><option value="meerdere">Meerdere gebruikers, met aanmelden</option></select>
      {modus === 'meerdere' && adminGemaakt && <p role="status">Het beheerdersaccount bestaat al; de opgeslagen accounts blijven staan.</p>}
      {modus === 'meerdere' && !adminGemaakt && <><label className="form-label" htmlFor="wizard-naam">Beheerdersnaam</label><input id="wizard-naam" className={velden} autoComplete="username" value={naam} onChange={e => zetNaam(e.target.value)} />
        <label className="form-label" htmlFor="wizard-wachtwoord">Beheerderswachtwoord (minimaal 10 tekens)</label><input id="wizard-wachtwoord" className={velden} type="password" autoComplete="current-password" value={wachtwoord} onChange={e => zetWachtwoord(e.target.value)} /><small>Bestaat het account al, voer dan het huidige wachtwoord in. Anders maakt NZBstreamer het eerste beheerdersaccount aan.</small>
        <label className="form-label" htmlFor="wizard-code">Installatiecode (alleen nodig vanaf een andere computer)</label><input id="wizard-code" className={velden} autoComplete="off" value={code} onChange={e => zetCode(e.target.value)} /></>}
    </>}
    {stap === 2 && <><h2 className="h5">Nieuwsserver</h2><p>De servergegevens zijn nodig om spots te laden en bestanden af te spelen.</p>
      <label className="form-label" htmlFor="wizard-host">Adres</label><input id="wizard-host" className={velden} autoComplete="url" value={host} onChange={e => { zetHost(e.target.value); zetTestOk(false) }} />
      <div className="row"><div className="col"><label className="form-label" htmlFor="wizard-poort">Poort</label><input id="wizard-poort" className={velden} type="number" value={poort} onChange={e => { zetPoort(Number(e.target.value)); zetTestOk(false) }} /></div><div className="col d-flex align-items-center"><div className="form-check"><input id="wizard-tls" className="form-check-input" type="checkbox" checked={ssl} onChange={e => { zetSsl(e.target.checked); zetTestOk(false) }} /><label className="form-check-label" htmlFor="wizard-tls">TLS gebruiken</label></div></div></div>
      <label className="form-label" htmlFor="wizard-gebruiker">Gebruikersnaam</label><input id="wizard-gebruiker" className={velden} autoComplete="username" value={gebruiker} onChange={e => { zetGebruiker(e.target.value); zetTestOk(false) }} />
      <label className="form-label" htmlFor="wizard-news-wachtwoord">Wachtwoord</label><input id="wizard-news-wachtwoord" className={velden} type="password" autoComplete="new-password" value={newsWachtwoord} onChange={e => { zetNewsWachtwoord(e.target.value); zetTestOk(false) }} />
      <label className="form-label" htmlFor="wizard-verbindingen">Maximaal aantal verbindingen</label><input id="wizard-verbindingen" className={velden} type="number" min="2" max="100" value={verbindingen} onChange={e => { zetVerbindingen(Number(e.target.value)); zetTestOk(false) }} />
      <button className="btn btn-outline-primary" type="button" disabled={bezig || !host.trim()} onClick={() => void test()}>Test verbinding</button>
    </>}
    {stap === 3 && <><h2 className="h5">Spots en cijfers</h2><label className="form-label" htmlFor="wizard-dagen">Spots ophalen van de afgelopen dagen (leeg = alles)</label><input id="wizard-dagen" className={velden} type="number" min="1" value={dagen} onChange={e => zetDagen(e.target.value)} />
      <label className="form-label" htmlFor="wizard-tmdb">TMDB-sleutel (optioneel)</label><input id="wizard-tmdb" className={velden} type="password" autoComplete="new-password" value={tmdb} onChange={e => { zetTmdb(e.target.value); zetTmdbTestOk(false) }} /><small>TMDB levert filmposters en filminformatie. Een sleutel kun je gratis aanvragen bij themoviedb.org.</small><div className="mb-3"><button className="btn btn-outline-primary" type="button" disabled={bezig || !tmdb.trim()} onClick={() => void testMetaSleutel('tmdb')}>TMDB-sleutel testen</button></div>
      <label className="form-label" htmlFor="wizard-mdblist">MDBList-sleutel (optioneel)</label><input id="wizard-mdblist" className={velden} type="password" autoComplete="new-password" value={mdbListSleutel} onChange={e => { zetMdbListSleutel(e.target.value); zetMdbListTestOk(false) }} /><small>MDBList levert aanvullende filmscores. Je kunt dit later instellen bij Posters.</small><div className="mt-2"><button className="btn btn-outline-primary" type="button" disabled={bezig || !mdbListSleutel.trim()} onClick={() => void testMetaSleutel('mdblist')}>MDBList-sleutel testen</button></div></>}
    {stap === 4 && <><h2 className="h5">Downloaden</h2><p>Leeg laten gebruikt de datamap van NZBstreamer. Je kunt SABnzbd optioneel koppelen.</p>
      <label className="form-label" htmlFor="wizard-downloadmap">Downloadmap (optioneel)</label><ServerMapKiezer id="wizard-downloadmap" value={downloadMap} onChange={zetDownloadMap} />
      <label className="form-label" htmlFor="wizard-sab-url">SABnzbd-adres</label><input id="wizard-sab-url" className={velden} type="url" placeholder="http://localhost:8080" value={sabUrl} onChange={e => { zetSabUrl(e.target.value); zetSabTestOk(false) }} />
      <label className="form-label" htmlFor="wizard-sab-sleutel">SABnzbd API-sleutel</label><input id="wizard-sab-sleutel" className={velden} type="password" autoComplete="new-password" value={sabSleutel} onChange={e => { zetSabSleutel(e.target.value); zetSabTestOk(false) }} />
      <button className="btn btn-outline-primary" type="button" disabled={bezig || !sabUrl.trim() || !sabSleutel.trim()} onClick={() => void testSab()}>Test SABnzbd</button></>}
    {stap === 5 && <><h2 className="h5">Plugins</h2><p>Kies optioneel plugin-ZIP-bestanden. Je vindt ze naast de server-ZIP in het releasepakket. Na installeren kun je de korte instellingen meteen invullen.</p><label className="form-label" htmlFor="wizard-plugins">Pluginpakketten (.zip)</label><input id="wizard-plugins" className={velden} type="file" accept=".zip,application/zip" multiple onChange={e => zetPluginPakketten(Array.from(e.target.files ?? []))} />{pluginPakketten.length > 0 && <><ul>{pluginPakketten.map(p => <li key={`${p.name}-${p.size}`}>{p.name}</li>)}</ul><button className="btn btn-outline-primary" type="button" disabled={bezig} onClick={() => void verder()}>Plugins installeren</button></>}{pluginLaden && <p role="status">Plugininstellingen laden…</p>}{pluginLijst.map(plugin => <fieldset className="border rounded p-3 mt-3" key={plugin.id}><legend className="float-none w-auto px-2 fs-6">{plugin.naam}</legend>{plugin.omschrijving && <p>{plugin.omschrijving}</p>}{plugin.instellingen?.map(instelling => { const id = `wizard-plugin-${plugin.id}-${instelling.sleutel}`; const waarde = pluginWijzigingen[plugin.id]?.[instelling.sleutel] ?? pluginInstellingen[plugin.id]?.waarden[instelling.sleutel] ?? instelling.standaard ?? ''; const wijzig = (nieuw: unknown) => zetPluginWijzigingen(vorige => { const instellingen = { ...vorige[plugin.id] }; if (nieuw === '' && instelling.soort !== 'aan') delete instellingen[instelling.sleutel]; else instellingen[instelling.sleutel] = nieuw; return { ...vorige, [plugin.id]: instellingen } }); return <div className="mb-3" key={instelling.sleutel}><label className="form-label" htmlFor={id}>{instelling.label}</label>{instelling.soort === 'aan' ? <input id={id} type="checkbox" className="form-check-input d-block" checked={Boolean(waarde)} onChange={e => wijzig(e.target.checked)} /> : instelling.soort === 'keuze' ? <select id={id} className={velden} value={String(waarde)} onChange={e => wijzig(e.target.value)}>{(instelling.keuzes ?? []).map(keuze => <option key={keuze}>{keuze}</option>)}</select> : <input id={id} className={velden} type={instelling.soort === 'geheim' ? 'password' : instelling.soort === 'getal' ? 'number' : 'text'} autoComplete={instelling.soort === 'geheim' ? 'new-password' : undefined} placeholder={instelling.soort === 'geheim' && pluginInstellingen[plugin.id]?.geheimen[instelling.sleutel] ? 'Ingevuld; leeg laten om te behouden' : undefined} value={String(waarde)} min={instelling.min ?? undefined} max={instelling.max ?? undefined} onChange={e => wijzig(instelling.soort === 'getal' ? e.target.value === '' ? '' : Number(e.target.value) : e.target.value)} />}{instelling.uitleg && <small className="d-block">{instelling.uitleg}</small>}</div>})}{!plugin.instellingen?.length && <p className="mb-0">Deze plugin heeft geen instelvelden.</p>}</fieldset>)}</>}
    {stap === 6 && <><h2 className="h5">Klaar</h2><p>De ingevulde basis is opgeslagen. Bibliotheek en plugins kun je later bij Instellingen en Plugins invullen.</p><button className="btn btn-primary" type="button" disabled={bezig} onClick={() => void afronden()}>{bezig ? 'Even wachten…' : 'Naar NZBstreamer'}</button></>}
    {stap === 3 && !achtergrondGereed && <p role="status">Bestaande spotinstellingen laden…</p>}
    {stap < 6 && <div className="d-flex gap-2 mt-4">{stap > 0 && <button className="btn btn-outline-secondary" type="button" disabled={bezig} onClick={() => zetStap(s => s - 1)}>Terug</button>}<button className="btn btn-primary" type="button" disabled={bezig || (stap === 1 && modus === 'meerdere' && !adminGemaakt && (!naam.trim() || wachtwoord.length < 10)) || (stap === 3 && !achtergrondGereed) || (stap === 4 && Boolean(sabUrl.trim()) && !sabTestOk)} onClick={() => void verder()}>{bezig ? 'Even wachten…' : stap === 1 && modus === 'meerdere' && !adminGemaakt ? 'Beheerder instellen en verder' : 'Verder'}</button>{stap >= 2 && stap < 6 && <button className="btn btn-outline-secondary" type="button" disabled={bezig || (stap === 3 && !achtergrondGereed)} onClick={() => void overslaan()}>Overslaan</button>}</div>}
    </div>
  </main>
}

export default InstallatieWizard
