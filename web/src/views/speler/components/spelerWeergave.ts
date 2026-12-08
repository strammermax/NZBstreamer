export type SpelerWeergave = 'pagina' | 'popup' | 'venster' | 'tabblad'
export const sleutelSpelerWeergave = 'nzbstreamer.speler.weergave'
const SLEUTEL_LAADDOORZICHT = 'nzbstreamer.speler.laaddoorschijn'
export const STANDAARD_LAADTRANSPARANTIE = 45

export function leesSpelerWeergave(): SpelerWeergave {
  const waarde = localStorage.getItem(sleutelSpelerWeergave)
  return waarde === 'popup' || waarde === 'venster' || waarde === 'tabblad' ? waarde : 'pagina'
}

export function bewaarSpelerWeergave(waarde: SpelerWeergave) {
  localStorage.setItem(sleutelSpelerWeergave, waarde)
}

export function leesLaadschermTransparantie(): number {
  const rauw = localStorage.getItem(SLEUTEL_LAADDOORZICHT)
  if (rauw === null) return STANDAARD_LAADTRANSPARANTIE
  const waarde = Number(rauw)
  return Number.isInteger(waarde) && waarde >= 0 && waarde <= 85 ? waarde : STANDAARD_LAADTRANSPARANTIE
}

export function bewaarLaadschermTransparantie(waarde: number) {
  const veilig = Number.isInteger(waarde) ? Math.min(85, Math.max(0, waarde)) : STANDAARD_LAADTRANSPARANTIE
  localStorage.setItem(SLEUTEL_LAADDOORZICHT, String(veilig))
}
