// Wie is aangemeld. Zonder accounts staat alles open en is er niets te zien.
import { useQuery } from '@tanstack/react-query'
import { haal } from '@/api/client'

export type Aanmelding = { accountsAan: boolean; aangemeld: boolean; naam: string | null; rol: string | null }

export const useAanmelding = () => useQuery({ queryKey: ['aanmelding'], queryFn: () => haal<Aanmelding>('/api/aanmelden/status'), staleTime: 30_000, retry: false })

const json = (body: unknown) => ({ method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json' }, body: JSON.stringify(body) })

export const aanmelden = (naam: string, wachtwoord: string) => haal<Aanmelding>('/api/aanmelden', json({ naam, wachtwoord }))
export const eersteAccount = (naam: string, wachtwoord: string, instelcode?: string) => haal<Aanmelding>('/api/gebruikers/eerste', {
  ...json({ naam, wachtwoord }),
  ...(instelcode ? { headers: { 'Content-Type': 'application/json', Accept: 'application/json', 'X-Installatiecode': instelcode } } : {}),
})
export const afmelden = () => fetch('/api/aanmelden', { method: 'DELETE' })

// Sleutel waarmee een externe speler (zonder aanmelding) precies deze ene stream mag openen.
export const streamSleutel = (id: string) => haal<{ sleutel: string }>(`/api/sleutels/stream/${encodeURIComponent(id)}`, { method: 'POST', headers: { Accept: 'application/json' } })

// Helemaal opnieuw laden: dan blijft er niets van een andere gebruiker in het geheugen.
export const naarStart = (pad = '/') => { window.location.hash = pad; window.location.reload() }
