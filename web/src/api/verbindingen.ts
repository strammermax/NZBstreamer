import { ApiFout, haal } from './client'

export interface VerbindingenWijziging {
  host: string
  poort: number
  ssl: boolean
  gebruiker: string | null
  wachtwoord: string | null
  maxVerbindingen: number
  syncVerbindingen: number
  retentieJaren: number | null
  bijnaam?: string
}

export interface Verbindingen extends Omit<VerbindingenWijziging, 'wachtwoord'> {
  wachtwoordIngesteld: boolean
  streamVerbindingen: number
}

export interface VerbindingsTest {
  ok: boolean
  code: number | null
  melding: string
  ms: number
}

export interface SnelheidMeting { verbindingen: number; mBps: number; segmenten: number; fout: string | null }

export class VeldenFout extends Error {
  readonly fouten: Record<string, string>

  constructor(fouten: Record<string, string>) {
    super('Controleer de gemarkeerde velden.')
    this.fouten = fouten
  }
}

const pad = '/api/instellingen/verbindingen'

async function verstuur(url: string, method: 'PUT' | 'POST', waarden: VerbindingenWijziging) {
  const antwoord = await fetch(url, {
    method,
    headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify(waarden),
  })
  if (antwoord.status === 400) {
    const { fouten } = await antwoord.json() as { fouten: Record<string, string> }
    throw new VeldenFout(fouten)
  }
  if (!antwoord.ok) throw new ApiFout(antwoord.status, 'De server kon de verbinding niet verwerken.')
  return antwoord
}

export const verbindingenApi = {
  lees: (signal?: AbortSignal) => haal<Verbindingen>(pad, { signal }),
  opslaan: async (waarden: VerbindingenWijziging) => { await verstuur(pad, 'PUT', waarden) },
  test: async (waarden: VerbindingenWijziging): Promise<VerbindingsTest> => {
    const antwoord = await verstuur(`${pad}/test`, 'POST', waarden)
    return await antwoord.json() as VerbindingsTest
  },
  snelheidstest: (nzbId: string): Promise<SnelheidMeting[]> => haal<SnelheidMeting[]>(
    `${pad}/snelheidstest/${encodeURIComponent(nzbId)}`, { method: 'POST' }),
}
