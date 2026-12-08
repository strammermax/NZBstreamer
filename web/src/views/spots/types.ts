export type Spot = {
  tag: string
  spotterId: string | null
  waardering?: number | null; messageId: string
  titel: string
  poster: string // naam van de spotter
  categorie: number
  subCats: string[]
  grootte: number
  datum: string
  reacties?: number
  versies?: number
  groep?: string | null
}

export type FilmInfo = { waardering: number | null; titel?: string | null; jaar?: number | null; overview?: string | null }
