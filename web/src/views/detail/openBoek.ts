// Maakt van een opgehaald bestand iets dat het leesvenster kan tonen.
import { openBoek, type Boek } from './epub'

export const LEESBAAR = /\.(pdf|epub|cbr|cbz)$/i
export type Open = { titel: string; url?: string; boek?: Boek }

export async function maakLeesbaar(naam: string, data: Blob): Promise<Open> {
  const titel = naam.split(/[\\/]/).pop() ?? naam
  if (/\.pdf$/i.test(naam)) {
    if ((await data.slice(0, 5).text()) !== '%PDF-') throw new Error('Dit is geen geldig PDF-bestand.')
    return { titel, url: URL.createObjectURL(new Blob([data], { type: 'application/pdf' })) }
  }
  return { titel, boek: await openBoek(await data.arrayBuffer(), /\.cbz$/i.test(naam)) }
}
