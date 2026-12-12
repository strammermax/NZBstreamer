// API-laag: schermen gebruiken alleen `api`. Nu nepdata (nep.ts); straks de server (zelfde typen).
import * as nep from './nep'
import type { AchtergrondInstellingen, BekendWachtwoord, BibliotheekInstellingen, BibliotheekItem, Beschikbaarheid, Blacklist, Blokkade, ControleInstellingen, DownloadMapInstellingen, DownloadStatus, ExportImportVoorbeeld, GeenRuimte, GevondenOndertitel, MetadataInstellingen, MetadataWijziging, MovieHash, NzbInfo, Ondertitel, PluginImport, PluginInstallatie, PluginManifest, PluginStatus, PluginWaarden, ReleaseVoorkeur, SabnzbdInstellingen, SabnzbdToevoeging, SabnzbdWachtrij, ServerUpdates, ServerUpdateStatus, Spot, SpotInfo, SpotLijst, SpotVraag, SpotSyncStatus, SpotVolledig, SpotReactie, SteamSleutelStatus, SteamSpelInfo, TestInrichtingVoorbeeld, TestUitslag, Uitslag, WachtwoordInstellingen } from './typen'

type ApiErrorBody = { melding?: string; detail?: string; fouten?: Record<string, string> }

export class ApiFout extends Error {
  readonly status: number
  readonly fouten?: Record<string, string>
  constructor(status: number, bericht: string, fouten?: Record<string, string>) {
    super(bericht)
    this.status = status
    this.fouten = fouten
  }
}

export class DownloadGeenRuimte extends ApiFout {
  readonly ruimte: GeenRuimte
  constructor(ruimte: GeenRuimte) {
    super(507, ruimte.melding)
    this.ruimte = ruimte
  }
}

async function foutMelding(antwoord: Response, standaard: string) {
  try { const data = await antwoord.json() as ApiErrorBody; return data.melding ?? standaard } catch { return standaard }
}

function queryString(waarden: Record<string, string | undefined>) {
  const delen = Object.entries(waarden).filter(([, waarde]) => waarde !== undefined)
    .map(([naam, waarde]) => `${encodeURIComponent(naam)}=${encodeURIComponent(waarde!)}`)
  return delen.length ? `?${delen.join('&')}` : ''
}

export async function haal<T>(pad: string, init?: RequestInit): Promise<T> {
  const antwoord = await fetch(pad, { headers: { Accept: 'application/json' }, ...init })
  if (!antwoord.ok) {
    let bericht = `${pad}: ${antwoord.status} ${antwoord.statusText}`
    let fouten: Record<string, string> | undefined
    try { const data = await antwoord.json() as ApiErrorBody; bericht = data.melding ?? data.detail ?? data.fouten?.nzb ?? bericht; fouten = data.fouten } catch {}
    throw new ApiFout(antwoord.status, bericht, fouten)
  }
  if (antwoord.status === 204) return undefined as T      // gelukt, zonder inhoud
  return (await antwoord.json()) as T
}

export interface Gezondheid { status: string; versie: string }

export const api = {
  gezondheid: () => haal<Gezondheid>('/api/health'),
  installatieWizardStarten: () => haal<void>('/api/instellen/start', { method: 'POST' }),
  accountModusWijzigen: (waarden: { modus: 'een' | 'meerdere'; naam?: string; wachtwoord?: string; bevestiging?: string }) => haal<{ accountsAan: boolean; aangemeld: boolean; naam: string | null; rol: string | null }>('/api/instellingen/modus', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) }),
  instellingenExporteren: async (wachtwoord: string) => {
    const r = await fetch('/api/instellingen/export', { method: 'POST', headers: { Accept: 'application/octet-stream', 'Content-Type': 'application/json' }, body: JSON.stringify({ wachtwoord }) })
    if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, `Instellingen exporteren mislukt (${r.status}).`))
    return await r.blob()
  },
  instellingenImporteren: (invoer: PluginImport) => haal<void>('/api/instellingen/import', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(invoer) }),
  installatieImportVoorbeeld: (invoer: PluginImport, code?: string) => haal<ExportImportVoorbeeld>('/api/instellen/import/voorbeeld', { method: 'POST', headers: { 'Content-Type': 'application/json', ...(code ? { 'X-Installatiecode': code } : {}) }, body: JSON.stringify(invoer) }),
  installatieImporteren: (invoer: PluginImport, code?: string) => haal<void>('/api/instellen/import', { method: 'POST', headers: { 'Content-Type': 'application/json', ...(code ? { 'X-Installatiecode': code } : {}) }, body: JSON.stringify(invoer) }),
  installatieTestJsonVoorbeeld: (bestand: string, code?: string) => haal<TestInrichtingVoorbeeld>('/api/instellen/test-json/voorbeeld', { method: 'POST', headers: { 'Content-Type': 'application/json', ...(code ? { 'X-Installatiecode': code } : {}) }, body: JSON.stringify({ bestand }) }),
  installatieTestJsonImporteren: (bestand: File, plugins: File[], code?: string) => {
    const form = new FormData()
    form.append('bestand', bestand, bestand.name)
    for (const plugin of plugins) form.append('plugins', plugin, plugin.name)
    return haal<void>('/api/instellen/test-json', { method: 'POST', headers: code ? { 'X-Installatiecode': code } : {}, body: form })
  },
  blacklist: () => haal<Blacklist>('/api/instellingen/blacklist'),
  blacklistOpslaan: (url: string) => haal<Blacklist>('/api/instellingen/blacklist', { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify({ url }) }),
  blacklistBijwerken: () => haal<Blacklist>('/api/instellingen/blacklist/bijwerken', { method: 'POST' }),
  bibliotheekInstellingen: () => haal<BibliotheekInstellingen>('/api/instellingen/bibliotheek'),
  bibliotheekInstellingenOpslaan: async (waarden: BibliotheekInstellingen) => {
    const r = await fetch('/api/instellingen/bibliotheek', { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) })
    if (!r.ok) {
      let melding = `Bibliotheekinstellingen opslaan mislukt (${r.status}).`
      let fouten: Record<string, string> | undefined
      try { const data = await r.json() as ApiErrorBody; melding = data.melding ?? melding; fouten = data.fouten } catch {}
      throw new ApiFout(r.status, melding, fouten)
    }
  },
  bibliotheek: () => haal<BibliotheekItem[]>('/api/bibliotheek'),
  bibliotheekToevoegen: (nzbId: string) => haal<BibliotheekItem>('/api/bibliotheek', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ nzbId }) }),
  bibliotheekVerwijderen: async (nzbId: string) => {
    const r = await fetch(`/api/bibliotheek/${encodeURIComponent(nzbId)}`, { method: 'DELETE', headers: { Accept: 'application/json' } })
    if (!r.ok && r.status !== 404) throw new ApiFout(r.status, await foutMelding(r, `Verwijderen uit bibliotheek mislukt (${r.status}).`))
  },
  beschikbaarheidLijst: () => haal<Uitslag[]>('/api/beschikbaarheid'),
  beschikbaarheid: async (id: string): Promise<Beschikbaarheid | null> => {
    const pad = `/api/nzb/${encodeURIComponent(id)}/beschikbaarheid`
    const r = await fetch(pad, { headers: { Accept: 'application/json' } })
    if (r.status === 404) return null
    if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, `Beschikbaarheid ophalen mislukt (${r.status}).`))
    return await r.json() as Beschikbaarheid
  },
  beschikbaarheidControleren: (id: string) => haal<Beschikbaarheid>(`/api/nzb/${encodeURIComponent(id)}/beschikbaarheid`, { method: 'POST' }),
  controleInstellingen: () => haal<ControleInstellingen>('/api/instellingen/controle'),
  downloadMap: () => haal<DownloadMapInstellingen>('/api/instellingen/downloadmap'),
  downloadMapOpslaan: (map: string) => haal<DownloadMapInstellingen>('/api/instellingen/downloadmap', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ map }) }),
  downloadMapStandaard: () => haal<DownloadMapInstellingen>('/api/instellingen/downloadmap', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ wissen: true }) }),
  serverUpdates: () => haal<ServerUpdates>('/api/instellingen/updates'),
  serverUpdatesOpslaan: (waarden: { automatisch: boolean }) => haal<void>('/api/instellingen/updates', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) }),
  serverUpdatesControleren: () => haal<ServerUpdateStatus>('/api/instellingen/updates/controleren', { method: 'POST' }),
  controleInstellingenOpslaan: async (waarden: ControleInstellingen) => {
    const r = await fetch('/api/instellingen/controle', { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) })
    if (!r.ok) {
      let melding = `Usenet-controle opslaan mislukt (${r.status}).`
      let fouten: Record<string, string> | undefined
      try { const data = await r.json() as ApiErrorBody; melding = data.melding ?? melding; fouten = data.fouten } catch {}
      throw new ApiFout(r.status, melding, fouten)
    }
  },
  metadataInstellingen: () => haal<MetadataInstellingen>('/api/instellingen/metadata'),
  metadataInstellingenOpslaan: async (waarden: MetadataWijziging) => {
    const r = await fetch('/api/instellingen/metadata', { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) })
    if (!r.ok) {
      let melding = `Posters opslaan mislukt (${r.status}).`
      let fouten: Record<string, string> | undefined
      try { const data = await r.json() as ApiErrorBody; melding = data.melding ?? melding; fouten = data.fouten } catch {}
      throw new ApiFout(r.status, melding, fouten)
    }
  },
  steamInfo: (id: string, appid?: number) => haal<SteamSpelInfo>(`/api/spots/${encodeURIComponent(id)}/steam${appid ? `?appid=${appid}` : ''}`),
  steamSleutel: () => haal<SteamSleutelStatus>('/api/ik/steam-sleutel'),
  steamSleutelOpslaan: async (sleutel: string) => {
    const r = await fetch('/api/ik/steam-sleutel', { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify({ sleutel }) })
    if (!r.ok) throw new ApiFout(r.status, 'Steam-sleutel opslaan mislukt.')
  },
  metadataTesten: () => haal<{ melding: string }>('/api/instellingen/metadata/test', { method: 'POST' }),
  spotsInfo: (ids: string[]) => haal<SpotInfo[]>('/api/spots/info', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ids }) }),
  releaseVoorkeur: () => haal<ReleaseVoorkeur>('/api/instellingen/release'),
  releaseVoorkeurOpslaan: async (waarden: ReleaseVoorkeur) => {
    const r = await fetch('/api/instellingen/release', { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) })
    if (!r.ok) {
      let melding = `Releasevoorkeur opslaan mislukt (${r.status}).`
      let fouten: Record<string, string> | undefined
      try { const data = await r.json() as ApiErrorBody; melding = data.melding ?? melding; fouten = data.fouten } catch {}
      throw new ApiFout(r.status, melding, fouten)
    }
  },
  wachtwoorden: () => haal<BekendWachtwoord[]>('/api/wachtwoorden'),
  wachtwoordToevoegen: async (wachtwoord: string) => {
    const r = await fetch('/api/wachtwoorden', { method: 'POST', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify({ wachtwoord }) })
    if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, 'Wachtwoord toevoegen mislukt.'))
  },
  wachtwoordVerwijderen: async (wachtwoord: string, afzender: string | null) => {
    const params = new URLSearchParams({ wachtwoord, ...(afzender !== null ? { afzender } : {}) })
    const r = await fetch(`/api/wachtwoorden?${params}`, { method: 'DELETE', headers: { Accept: 'application/json' } })
    if (!r.ok && r.status !== 404) throw new ApiFout(r.status, await foutMelding(r, 'Wachtwoord verwijderen mislukt.'))
  },
  wachtwoordInstellingen: () => haal<WachtwoordInstellingen>('/api/instellingen/wachtwoorden'),
  wachtwoordInstellingenOpslaan: async (waarden: WachtwoordInstellingen) => {
    const r = await fetch('/api/instellingen/wachtwoorden', { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) })
    if (!r.ok) {
      let melding = `Wachtwoordinstellingen opslaan mislukt (${r.status}).`
      let fouten: Record<string, string> | undefined
      try { const data = await r.json() as ApiErrorBody; melding = data.melding ?? melding; fouten = data.fouten } catch {}
      throw new ApiFout(r.status, melding, fouten)
    }
  },
  achtergrondInstellingen: () => haal<AchtergrondInstellingen>('/api/instellingen/achtergrond'),
  achtergrondInstellingenOpslaan: async (waarden: AchtergrondInstellingen) => {
    await haal<void>('/api/instellingen/achtergrond', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) })
    return waarden
  },
  sabnzbdInstellingen: () => haal<SabnzbdInstellingen>('/api/instellingen/sabnzbd'),
  sabnzbdInstellingenOpslaan: (waarden: { url: string; apiSleutel?: string; sleutelWissen?: boolean; aan?: boolean }) => haal<SabnzbdInstellingen>('/api/instellingen/sabnzbd', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) }),
  sabnzbdTest: () => haal<TestUitslag>('/api/instellingen/sabnzbd/test', { method: 'POST' }),
  sabnzbdWachtrij: () => haal<SabnzbdWachtrij>('/api/sabnzbd/queue'),
  sabnzbdNzbToevoegen: (id: string) => haal<SabnzbdToevoeging>(`/api/sabnzbd/nzb/${encodeURIComponent(id)}`, { method: 'POST' }),
  sabnzbdWachtrijActie: async (actie: 'pause' | 'resume') => { const r = await fetch(`/api/sabnzbd/queue/${actie}`, { method: 'POST', headers: { Accept: 'application/json' } }); if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, 'SABnzbd-wachtrij bijwerken mislukt.')) },
  sabnzbdWachtrijVerwijderen: async (id: string) => { const r = await fetch(`/api/sabnzbd/queue/${encodeURIComponent(id)}`, { method: 'DELETE', headers: { Accept: 'application/json' } }); if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, 'Taak uit SABnzbd verwijderen mislukt.')) },
  plugins: () => haal<PluginManifest[]>('/api/plugins'),
  pluginStatus: () => haal<PluginStatus[]>('/api/plugins/status'),
  pluginStatusInstellen: (id: string, ingeschakeld: boolean) => haal<void>(`/api/plugins/${encodeURIComponent(id)}/status`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ingeschakeld }) }),
  pluginInstalleren: async (bestand: File) => {
    const r = await fetch('/api/plugins', { method: 'POST', headers: { Accept: 'application/json', 'Content-Type': 'application/zip' }, body: bestand })
    if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, `Plugin installeren mislukt (${r.status}).`))
    return await r.json() as PluginInstallatie
  },
  pluginVerwijderen: async (id: string, gegevens: boolean) => {
    const r = await fetch(`/api/plugins/${encodeURIComponent(id)}${gegevens ? '?gegevens=true' : ''}`, { method: 'DELETE', headers: { Accept: 'application/json' } })
    if (!r.ok && r.status !== 404) throw new ApiFout(r.status, await foutMelding(r, `Plugin verwijderen mislukt (${r.status}).`))
  },
  pluginExporteren: async (wachtwoord: string) => {
    const r = await fetch('/api/plugins/export', { method: 'POST', headers: { Accept: 'application/octet-stream', 'Content-Type': 'application/json' }, body: JSON.stringify({ wachtwoord }) })
    if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, `Plugininstellingen exporteren mislukt (${r.status}).`))
    return await r.blob()
  },
  pluginImporteren: (invoer: PluginImport) => haal<string[]>('/api/plugins/import', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(invoer) }),
  pluginInstellingen: (id: string) => haal<PluginWaarden>(`/api/plugins/${encodeURIComponent(id)}/instellingen`),
  pluginInstellingenOpslaan: async (id: string, waarden: Record<string, unknown>) => {
    const r = await fetch(`/api/plugins/${encodeURIComponent(id)}/instellingen`, { method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(waarden) })
    if (!r.ok) {
      let melding = `Plugininstellingen opslaan mislukt (${r.status}).`
      let fouten: Record<string, string> | undefined
      try { const data = await r.json() as ApiErrorBody; melding = data.melding ?? melding; fouten = data.fouten } catch {}
      throw new ApiFout(r.status, melding, fouten)
    }
  },
  films: nep.films,
  aantallen: nep.aantallen,
  spots: (vraag: SpotVraag = {}) => {
    const params = new URLSearchParams()
    for (const [key, value] of Object.entries(vraag)) if (value !== undefined && value !== '') params.set(key, String(value))
    return haal<SpotLijst>(`/api/spots${params.size ? `?${params}` : ''}`)
  },
  spotsBewaard: () => haal<string[]>('/api/spots/bewaard'),
  spotBewaren: (messageId: string, bewaren: boolean) => haal<void>(`/api/spots/${encodeURIComponent(messageId)}/bewaard`, { method: bewaren ? 'PUT' : 'DELETE' }),
  spotBeste: (groep: string) => haal<Spot>(`/api/spots/beste?groep=${encodeURIComponent(groep)}`),
  spotsSyncStatus: () => haal<SpotSyncStatus>('/api/spots/sync'),
  spotsSyncStart: () => haal<SpotSyncStatus>('/api/spots/sync', { method: 'POST' }),
  spot: (messageId: string) => haal<SpotVolledig>(`/api/spots/${encodeURIComponent(messageId)}`),
  spotReacties: (messageId: string) => haal<SpotReactie[]>(`/api/spots/${encodeURIComponent(messageId)}/reacties`),
  spotNzb: (messageId: string) => haal<NzbInfo>(`/api/spots/${encodeURIComponent(messageId)}/nzb`, { method: 'POST' }),
  spotAfbeeldingUrl: (messageId: string, breedte?: 200 | 400) => `/api/spots/${encodeURIComponent(messageId)}/afbeelding${breedte ? `?breedte=${breedte}` : ''}`,
  geblokkeerdeSpotters: () => haal<Blokkade[]>('/api/spots/geblokkeerd'),
  spotterBlokkeren: async (body: { spotterId: string; poster?: string; reden?: string }) => {
    const r = await fetch('/api/spots/geblokkeerd', { method: 'POST', headers: { Accept: 'application/json', 'Content-Type': 'application/json' }, body: JSON.stringify(body) })
    if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, 'Spotter blokkeren mislukt.'))
  },
  spotterDeblokkeer: async (spotterId: string) => {
    const r = await fetch(`/api/spots/geblokkeerd/${encodeURIComponent(spotterId)}`, { method: 'DELETE', headers: { Accept: 'application/json' } })
    if (!r.ok && r.status !== 404) throw new ApiFout(r.status, await foutMelding(r, 'Blokkade opheffen mislukt.'))
  },
  film: nep.film,
  streamStatus: nep.streamStatus,
  nzbOpenen: async (bestand: File) => haal<NzbInfo>('/api/nzb', { method: 'POST', headers: { 'Content-Type': 'application/x-nzb' }, body: bestand }),
  nzb: (id: string) => haal<NzbInfo>(`/api/nzb/${encodeURIComponent(id)}`),
  nzbBestandUrl: (id: string) => `/api/nzb/${encodeURIComponent(id)}/bestand`,
  plaatsReactie: nep.plaatsReactie,
  naarSab: nep.naarSab,
  blokkeer: nep.blokkeer,
  isGeblokkeerd: nep.isGeblokkeerd,
  nzbUrl: (id: string, bestand?: string) => `/api/nzb/${encodeURIComponent(id)}${bestand ? `?bestand=${encodeURIComponent(bestand)}` : ''}`,
  streamUrl: (releaseId: string, wachtwoord?: string, bestand?: string) => `/api/stream/${encodeURIComponent(releaseId)}${queryString({ wachtwoord, bestand })}`,
  mp4Url: (id: string, wachtwoord?: string, start = 0, bestand?: string) => `/api/stream/${encodeURIComponent(id)}/mp4${queryString({ wachtwoord, bestand, start: String(start) })}`,
  downloadStatus: async (id: string, signal?: AbortSignal): Promise<DownloadStatus | null> => {
    const r = await fetch(`/api/download/${encodeURIComponent(id)}`, { headers: { Accept: 'application/json' }, signal })
    if (r.status === 404) return null
    if (!r.ok) throw new ApiFout(r.status, `Downloadstatus ophalen mislukt (${r.status}).`)
    return await r.json() as DownloadStatus
  },
  // alles: ook zonder video geslaagd (boeken, muziek, apps).
  downloadStart: async (id: string, wachtwoord?: string, alles?: boolean): Promise<DownloadStatus> => {
    const vraag = new URLSearchParams()
    if (wachtwoord) vraag.set('wachtwoord', wachtwoord)
    if (alles) vraag.set('alles', 'true')
    const pad = `/api/download/${encodeURIComponent(id)}${vraag.size ? `?${vraag}` : ''}`
    const r = await fetch(pad, { method: 'POST', headers: { Accept: 'application/json' } })
    if (r.status === 507) throw new DownloadGeenRuimte(await r.json() as GeenRuimte)
    if (!r.ok) throw new ApiFout(r.status, await foutMelding(r, `Download starten mislukt (${r.status}).`))
    return await r.json() as DownloadStatus
  },
  downloadVerwijderen: async (id: string) => {
    const r = await fetch(`/api/download/${encodeURIComponent(id)}`, { method: 'DELETE' })
    if (!r.ok) throw new ApiFout(r.status, `Download verwijderen mislukt (${r.status}).`)
  },
  downloadBestanden: (id: string) => haal<{ nr: number; naam: string; grootte: number }[]>(`/api/download/${encodeURIComponent(id)}/bestanden`),
  downloadBestandUrl: (id: string, nr: number) => `/api/download/${encodeURIComponent(id)}/bestanden/${nr}`,
  // Zonder nummers: alles.
  downloadZipUrl: (id: string, naam: string, nummers: number[] = []) =>
    `/api/download/${encodeURIComponent(id)}/zip?${new URLSearchParams([['naam', naam], ...nummers.map((n) => ['nr', String(n)])])}`,
  downloadStreamUrl: (id: string) => `/api/download/${encodeURIComponent(id)}/stream`,
  ondertitels: (id: string) => haal<Ondertitel[]>(`/api/stream/${encodeURIComponent(id)}/ondertitels`),
  ondertitelUrl: (_id: string, ondertitel: Ondertitel) => ondertitel.url,
  onlineOndertitels: (vraag: { titel?: string; jaar?: number; seizoen?: number; aflevering?: number; tmdb?: number; imdb?: string; tvdb?: number; release?: string; hash?: string; talen?: string }) => {
    const params = new URLSearchParams()
    for (const [sleutel, waarde] of Object.entries(vraag)) if (waarde !== undefined && waarde !== '') params.set(sleutel, String(waarde))
    return haal<GevondenOndertitel[]>(`/api/plugin/ondertitels/zoek${params.size ? `?${params}` : ''}`)
  },
  movieHash: (id: string) => haal<MovieHash>(`/api/nzb/${encodeURIComponent(id)}/moviehash`),
  onlineOndertitelUrl: (id: string) => `/api/plugin/ondertitels/ondertitel/${encodeURIComponent(id)}`,
}
