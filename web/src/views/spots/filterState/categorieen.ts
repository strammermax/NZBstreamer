import type { Categorie } from '../../../api/typen'

export const CATEGORIEEN: { id: Categorie; naam: string; icoon: string }[] = [
  { id: 'beeld', naam: 'Films', icoon: '🎬' },
  { id: 'series', naam: 'Series', icoon: '📺' },
  { id: 'muziek', naam: 'Muziek', icoon: '🎵' },
  { id: 'spellen', naam: 'Spellen', icoon: '🎮' },
  { id: 'applicaties', naam: 'Apps', icoon: '💻' },
  { id: 'boeken', naam: 'Boeken', icoon: '📚' },
  { id: 'erotiek', naam: 'Erotiek', icoon: '🔞' },
]

export type ZoekvraagUi = { tekst?: string; veld?: 'alles' | 'titel' | 'spotter' | 'jaar'; categorie?: Categorie | 'nieuw' | 'laatste24'; subfilters?: string[]; bewaard?: boolean; sorteer?: 'datum' | 'titel' | 'grootte' | 'afzender' | 'score'; oplopend?: boolean }
