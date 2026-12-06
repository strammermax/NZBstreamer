export type SpelerWeergave = 'pagina' | 'popup' | 'venster' | 'tabblad'
export const sleutelSpelerWeergave = 'nzbstreamer.speler.weergave'

export function leesSpelerWeergave(): SpelerWeergave {
  const waarde = localStorage.getItem(sleutelSpelerWeergave)
  return waarde === 'popup' || waarde === 'venster' || waarde === 'tabblad' ? waarde : 'pagina'
}

export function bewaarSpelerWeergave(waarde: SpelerWeergave) {
  localStorage.setItem(sleutelSpelerWeergave, waarde)
}
