import { createContext, useContext } from 'react'

// id blijft gelijk; src wisselt naar het uitgepakte bestand als rechtstreeks spelen niet kan.
export type Spoor = { id: string; nzbId: string; bestand: string; src: string; titel: string; hoes: string; voorbeeldSec?: number }
export type Muziekspeler = { huidig: Spoor | null; speel: (lijst: Spoor[], vanaf: number) => void }

export const MuziekContext = createContext<Muziekspeler>({ huidig: null, speel: () => {} })
export const useMuziekspeler = () => useContext(MuziekContext)
