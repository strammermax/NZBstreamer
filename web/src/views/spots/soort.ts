import type { Spot } from './types'

export const grootte = (bytes: number) => (bytes >= 1024 ** 3 ? `${(bytes / 1024 ** 3).toFixed(2)} GB` : `${(bytes / 1024 ** 2).toFixed(1)} MB`)
export const datum = (iso: string) => new Date(iso).toLocaleString('nl-NL', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })

export function soort(spot: Spot) {
  if (spot.categorie === 1) return { naam: 'Muziek', icoon: 'music', kleur: '#ec4899' }
  if (spot.categorie === 2) return { naam: 'Spellen', icoon: 'target', kleur: '#10b981' }
  if (spot.categorie === 3) return { naam: 'Apps', icoon: 'monitor', kleur: '#0ea5e9' }
  if (spot.subCats.includes('z1')) return { naam: 'Series', icoon: 'tv', kleur: '#8b5cf6' }
  if (spot.subCats.includes('z2')) return { naam: 'Boeken', icoon: 'book-open', kleur: '#f59e0b' }
  if (spot.subCats.includes('z3')) return { naam: 'Erotiek', icoon: 'eye-off', kleur: '#ef4444' }
  return { naam: 'Films', icoon: 'film', kleur: '#f97316' }
}
