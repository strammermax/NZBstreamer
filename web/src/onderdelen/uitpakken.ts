// Uit een gecomprimeerd archief kan niet rechtstreeks worden gelezen of gespeeld: dan haalt en pakt de server het
// eerst uit. Dit geeft het adres van één bestand, hoe het ook is ingepakt.
import { api } from '@/api/client'

const kort = (naam: string) => (naam.split(/[\\/]/).pop() ?? naam).toLowerCase()
const wacht = () => new Promise((klaar) => setTimeout(klaar, 1000))

export const streamAdres = (nzbId: string, naam: string) => `/api/stream/${encodeURIComponent(nzbId)}?bestand=${encodeURIComponent(naam)}`

async function uitgepakt(nzbId: string, naam: string, meld: (stap: string) => void) {
  let d = await api.downloadStatus(nzbId)
  if (!d || d.fase === 'fout') d = await api.downloadStart(nzbId, undefined, true)
  while (d && d.fase !== 'klaar' && d.fase !== 'fout') {
    meld(`Eerst uitpakken: ${d.fase} ${d.procent}%`)
    await wacht()
    d = await api.downloadStatus(nzbId)
  }
  if (d?.fase !== 'klaar') throw new Error(d?.melding || 'Uitpakken is mislukt.')
  const gevonden = (await api.downloadBestanden(nzbId)).find((b) => kort(b.naam) === kort(naam))
  if (!gevonden) throw new Error('Het bestand is niet gevonden na het uitpakken. Gebruik DDL.')
  return api.downloadBestandUrl(nzbId, gevonden.nr)
}

export async function bestandAdres(nzbId: string, naam: string, meld: (stap: string) => void) {
  // Eerst één byte: zo weten we of het rechtstreeks kan.
  const adres = streamAdres(nzbId, naam)
  const proef = await fetch(adres, { headers: { Range: 'bytes=0-0' } })
  if (proef.ok) {
    await proef.arrayBuffer()
    return adres
  }
  // 409: niet rechtstreeks te lezen.
  if (proef.status === 409) return uitgepakt(nzbId, naam, meld)
  throw new Error(((await proef.json().catch(() => null)) as { melding?: string } | null)?.melding ?? 'Dit bestand kon niet worden geopend.')
}

export function bewaarAls(adres: string, naam: string) {
  const link = document.createElement('a')
  link.href = adres
  link.download = naam.split(/[\\/]/).pop() ?? naam
  link.click()
}
