export type Categorie = 'beeld' | 'series' | 'boeken' | 'muziek' | 'spellen' | 'applicaties' | 'erotiek'

export interface FilmKaart {
  id: string
  titel: string
  jaar?: number
  poster?: string
  categorie: Categorie
  kwaliteit?: string        // bijv. HD, x264, 2160p
  grootte: number           // bytes
  beschikbaar: boolean      // compleet op Usenet (groen vinkje)
  datum: string             // ISO, voor sorteren op leeftijd
  afzender: string
}

export interface Release { id: string; naam: string; grootte: number; kwaliteit?: string }

export interface FilmDetail extends FilmKaart {
  duurMin?: number
  genres: string[]
  beschrijving?: string
  releases: Release[]
}

export interface StreamStatus { status: 'bezig' | 'klaar' | 'fout'; procent?: number; fout?: string }

export type Sortering = 'leeftijd' | 'titel' | 'grootte'
export interface Zoekvraag { tekst?: string; veld?: 'titel' | 'afzender' | 'tag'; categorie?: Categorie | 'nieuw' | 'laatste24'; sorteer?: Sortering; aflopend?: boolean }
