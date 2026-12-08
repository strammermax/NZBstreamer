// De bestandsnamen in een (RAR-)archief, gelezen door de server.
export type ArchiefBestand = { naam: string; bytes: number | null }
type Inhoud = { bestanden?: { naam: string; grootte: number | null }[]; melding?: string }

export const kort = (naam: string) => naam.split(/[\\/]/).pop() ?? naam
export const opVolgorde = (a: ArchiefBestand, b: ArchiefBestand) => a.naam.localeCompare(b.naam, 'nl', { numeric: true, sensitivity: 'base' })

export async function inArchief(id: string): Promise<ArchiefBestand[]> {
  const antwoord = await fetch(`/api/nzb/${encodeURIComponent(id)}/inhoud`)
  const gegevens = (await antwoord.json().catch(() => null)) as Inhoud | null
  if (!antwoord.ok) throw new Error(gegevens?.melding ?? 'De inhoud van het archief kon niet worden gelezen.')
  return (gegevens?.bestanden ?? []).map((b) => ({ naam: b.naam, bytes: b.grootte }))
}
