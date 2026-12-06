// Dunne API-laag. Later gegenereerd uit de OpenAPI van de server; schermen gebruiken alleen deze functies.
export class ApiFout extends Error {
  readonly status: number
  constructor(status: number, bericht: string) {
    super(bericht)
    this.status = status
  }
}

export async function haal<T>(pad: string, init?: RequestInit): Promise<T> {
  const antwoord = await fetch(pad, { headers: { Accept: 'application/json' }, ...init })
  if (!antwoord.ok) throw new ApiFout(antwoord.status, `${pad}: ${antwoord.status} ${antwoord.statusText}`)
  return (await antwoord.json()) as T
}

export interface Gezondheid {
  status: string
  versie: string
}

export const api = {
  gezondheid: () => haal<Gezondheid>('/api/health'),
}
