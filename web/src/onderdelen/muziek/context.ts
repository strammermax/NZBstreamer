import { createContext, useContext } from 'react'

export type Spoor = { src: string; titel: string; hoes: string }
export type Muziekspeler = { huidig: Spoor | null; speel: (lijst: Spoor[], vanaf: number) => void }

export const MuziekContext = createContext<Muziekspeler>({ huidig: null, speel: () => {} })
export const useMuziekspeler = () => useContext(MuziekContext)
