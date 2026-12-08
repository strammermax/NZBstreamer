// De omgezette stream begint na doorspoelen weer bij 0; de ondertitelregels moeten evenveel terugschuiven.
const klaar = new WeakSet<HTMLTrackElement>()

function schuif(track: TextTrack, seconden: number) {
  for (const cue of Array.from(track.cues ?? [])) {
    if (cue.endTime <= seconden) track.removeCue(cue)
    else {
      cue.startTime = Math.max(0, cue.startTime - seconden)
      cue.endTime -= seconden
    }
  }
}

/** Ref voor <track>: schuift de regels eenmalig zodra het bestand geladen is. */
export const verschuifOndertitels = (seconden: number) => (element: HTMLTrackElement | null) => {
  if (!element || seconden <= 0 || klaar.has(element)) return
  klaar.add(element)
  element.addEventListener('load', () => schuif(element.track, seconden), { once: true })
}
