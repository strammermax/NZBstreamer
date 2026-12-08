// Een EPUB (of CBZ-strip) is een zip. Zelf uitpakken en elk hoofdstuk als losse, kale pagina opbouwen.
// De inhoud komt van onbekenden: geen scripts, geen links en niets van buiten (zie de CSP hieronder en de sandbox in de lezer).
const MAX_ONDERDEEL = 25 * 1024 * 1024

type Onderdeel = { methode: number; start: number; lengte: number }

function inhoudsopgave(buffer: ArrayBuffer) {
  const v = new DataView(buffer)
  let einde = buffer.byteLength - 22
  while (einde >= 0 && v.getUint32(einde, true) !== 0x06054b50) einde--
  if (einde < 0) throw new Error('Dit bestand is beschadigd (geen geldige zip).')
  const lijst = new Map<string, Onderdeel>()
  let plek = v.getUint32(einde + 16, true)
  for (let i = v.getUint16(einde + 10, true); i > 0; i--) {
    const naamLengte = v.getUint16(plek + 28, true)
    const kop = v.getUint32(plek + 42, true)
    const naam = new TextDecoder().decode(new Uint8Array(buffer, plek + 46, naamLengte))
    lijst.set(naam, { methode: v.getUint16(plek + 10, true), lengte: v.getUint32(plek + 20, true), start: kop + 30 + v.getUint16(kop + 26, true) + v.getUint16(kop + 28, true) })
    plek += 46 + naamLengte + v.getUint16(plek + 30, true) + v.getUint16(plek + 32, true)
  }
  return lijst
}

async function uitpakken(buffer: ArrayBuffer, o: Onderdeel): Promise<Uint8Array<ArrayBuffer>> {
  const ruw = new Uint8Array(buffer, o.start, o.lengte)
  if (o.methode === 0) return ruw.slice()
  if (o.methode !== 8) throw new Error('Dit boek is op een niet-ondersteunde manier ingepakt.')
  const lezer = new Blob([ruw]).stream().pipeThrough(new DecompressionStream('deflate-raw')).getReader()
  const delen: Uint8Array<ArrayBuffer>[] = []
  let totaal = 0
  for (;;) {
    const { done, value } = await lezer.read()
    if (done) break
    totaal += value.length
    if (totaal > MAX_ONDERDEEL) { await lezer.cancel(); throw new Error('Een onderdeel van dit boek is te groot.') }
    delen.push(value)
  }
  return new Uint8Array(await new Blob(delen).arrayBuffer())
}

const SOORTEN: Record<string, string> = { jpg: 'image/jpeg', jpeg: 'image/jpeg', png: 'image/png', gif: 'image/gif', webp: 'image/webp', svg: 'image/svg+xml' }
const soortVan = (naam: string) => SOORTEN[naam.split('.').pop()?.toLowerCase() ?? '']
const dataUrl = (bytes: Uint8Array<ArrayBuffer>, type: string) => new Promise<string>((klaar) => {
  const r = new FileReader()
  r.onload = () => klaar(String(r.result))
  r.readAsDataURL(new Blob([bytes], { type }))
})
// Pad ten opzichte van het bestand dat ernaar verwijst.
const pad = (vanaf: string, verwijzing: string) => decodeURIComponent(new URL(verwijzing, `zip://x/${vanaf}`).pathname.slice(1))

const pagina = (body: string) => `<!doctype html><html><head><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'"><style>body{max-width:42rem;margin:0 auto;padding:1.5rem;font:1.15rem/1.6 Georgia,serif;color:#222;background:#fff;overflow-wrap:break-word}img,svg{max-width:100%;height:auto}</style></head><body>${body}</body></html>`

export type Boek = { aantal: number; hoofdstuk: (nr: number) => Promise<string> }

export async function openBoek(buffer: ArrayBuffer, strip: boolean): Promise<Boek> {
  const zip = inhoudsopgave(buffer)
  const lees = async (naam: string) => {
    const o = zip.get(naam)
    if (!o) throw new Error('Dit boek mist een onderdeel.')
    return uitpakken(buffer, o)
  }
  const tekst = async (naam: string) => new TextDecoder().decode(await lees(naam))
  const plaatje = async (naam: string) => (zip.has(naam) && soortVan(naam) ? dataUrl(await lees(naam), soortVan(naam)) : '')

  if (strip) {
    const bladen = [...zip.keys()].filter(soortVan).sort((a, b) => a.localeCompare(b, 'nl', { numeric: true }))
    if (!bladen.length) throw new Error('Geen pagina’s gevonden in deze strip.')
    return { aantal: bladen.length, hoofdstuk: async (nr) => pagina(`<img src="${await plaatje(bladen[nr])}" alt="Pagina ${nr + 1}">`) }
  }

  const xml = (s: string) => new DOMParser().parseFromString(s, 'application/xml')
  const opfPad = xml(await tekst('META-INF/container.xml')).querySelector('rootfile')?.getAttribute('full-path')
  if (!opfPad) throw new Error('Dit is geen geldig EPUB-bestand.')
  const opf = xml(await tekst(opfPad))
  const bestanden = new Map([...opf.getElementsByTagNameNS('*', 'item')].map((i) => [i.getAttribute('id'), i.getAttribute('href') ?? '']))
  const volgorde = [...opf.getElementsByTagNameNS('*', 'itemref')].map((i) => bestanden.get(i.getAttribute('idref'))).filter(Boolean).map((h) => pad(opfPad, h!))
  if (!volgorde.length) throw new Error('Dit boek heeft geen hoofdstukken.')

  return {
    aantal: volgorde.length,
    hoofdstuk: async (nr) => {
      const doc = new DOMParser().parseFromString(await tekst(volgorde[nr]), 'text/html')
      doc.querySelectorAll('script,style,link,meta,base,iframe,object,embed,form').forEach((e) => e.remove())
      doc.querySelectorAll('a').forEach((a) => a.removeAttribute('href'))
      for (const e of doc.querySelectorAll('img, image')) {
        const veld = e.localName === 'img' ? 'src' : e.hasAttribute('href') ? 'href' : 'xlink:href'
        const bron = e.getAttribute(veld)
        if (bron) e.setAttribute(veld, await plaatje(pad(volgorde[nr], bron)))
        e.removeAttribute('srcset')
      }
      return pagina(doc.body.innerHTML)
    },
  }
}
