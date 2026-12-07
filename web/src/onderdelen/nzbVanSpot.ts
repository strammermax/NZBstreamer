// Welke NZB bij een spot hoort, voor zover al eens gecontroleerd (de server heeft daar nog geen opzoekadres voor).
const sleutel = (spotId: string) => `nzbstreamer.nzbvanspot.${spotId}`

export function leesNzbVanSpot(spotId: string): string {
  try {
    return localStorage.getItem(sleutel(spotId)) ?? ''
  } catch {
    return ''
  }
}

export function zetNzbVanSpot(spotId: string, nzbId: string) {
  try {
    localStorage.setItem(sleutel(spotId), nzbId)
  } catch {
    /* opslag geblokkeerd */
  }
}
