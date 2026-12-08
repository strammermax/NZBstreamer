// Het wachtscherm vóór het afspelen, 1 op 1 naar onze eigen webspeler-plugin voor Start (movieserieswebspeler/speler.js).
import { useEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react'
import type { DownloadStatus } from '../../../api/typen'
import { haal } from '../../../api/client'
import { bewaarGezieneTrailer, leesGezieneTrailers, magTrailerStarten, type BioscoopTrailer } from './trailers'
import { YouTubeTrailer } from './YouTubeTrailer'
import styles from './Speler.module.css'
import { leesLaadschermTransparantie } from './spelerWeergave'

const STAPPEN = ['downloaden', 'herstellen', 'uitpakken', 'klaar'] as const
const NAMEN = { downloaden: 'Downloaden', herstellen: 'Repareren', uitpakken: 'Uitpakken', klaar: 'Afspelen' }
const gb = (bytes: number) => `${(bytes / 1024 ** 3).toFixed(bytes >= 10 * 1024 ** 3 ? 1 : 2).replace('.', ',')} GB`
const duur = (s: number) => s >= 3600 ? `${Math.floor(s / 3600)} u ${Math.round(s % 3600 / 60)} min` : s >= 60 ? `${Math.floor(s / 60)} min ${s % 60} s` : `${s} s`

// Snelheid uit opeenvolgende metingen, gladgestreken zodat het getal niet springt.
function useSnelheid(fase: string | undefined, gedaan: number) {
  const [meting, setMeting] = useState({ fase, gedaan, tijd: 0, snelheid: 0 })
  useEffect(() => {
    const tijd = Date.now()
    setMeting(vorige => {
      if (vorige.fase !== fase || !vorige.tijd) return { fase, gedaan, tijd, snelheid: 0 }
      if (gedaan <= vorige.gedaan) return vorige
      const nu = (gedaan - vorige.gedaan) / Math.max(0.2, (tijd - vorige.tijd) / 1000)
      return { fase, gedaan, tijd, snelheid: vorige.snelheid ? vorige.snelheid * 0.6 + nu * 0.4 : nu }
    })
  }, [fase, gedaan])
  return meting.snelheid
}

export function Voorbereiden({ titel, poster, status, reden, laden, stil, releaseId, tmdbId, trailersAan, onTrailerActief, children }: { titel: string; poster?: string; status: DownloadStatus | null; reden: string; laden: boolean; stil: boolean; releaseId: string; tmdbId?: number; trailersAan: boolean; onTrailerActief: (actief: boolean) => void; children?: ReactNode }) {
  const [trailers, setTrailers] = useState<BioscoopTrailer[]>([])
  const [trailerNr, setTrailerNr] = useState(0)
  const trailerAanvraag = useRef(false)
  const trailer = trailers[trailerNr]
  const lokaalGemeten = useSnelheid(status?.fase, status?.gedaan ?? 0)
  const snelheid = status?.snelheid && status.snelheid > 0 ? status.snelheid : lokaalGemeten
  const totaal = status?.totaal ?? 0
  const gedaan = status?.gedaan ?? 0
  const rest = status?.restSeconden ?? (snelheid > 0 ? Math.ceil((totaal - gedaan) / snelheid) : 0)
  const restSeconden = rest > 0 ? rest : null

  useEffect(() => {
    setTrailers([])
    setTrailerNr(0)
    trailerAanvraag.current = false
  }, [releaseId])

  useEffect(() => {
    if (!trailersAan || trailerAanvraag.current || !magTrailerStarten(restSeconden) || status?.fase === 'fout') return
    trailerAanvraag.current = true
    const vraag = new URLSearchParams({ nzb: releaseId, gezien: leesGezieneTrailers().join(',') })
    if (tmdbId && tmdbId > 0) vraag.set('tmdb', String(tmdbId))
    void haal<{ trailers: BioscoopTrailer[] }>(`/api/plugin/trailer/trailers?${vraag}`).then(r => setTrailers(r.trailers ?? [])).catch(() => setTrailers([]))
  }, [releaseId, tmdbId, trailersAan, restSeconden, status?.fase])

  useEffect(() => {
    if (trailer) bewaarGezieneTrailer(trailer.youtube)
    onTrailerActief(Boolean(trailer))
    return () => onTrailerActief(false)
  }, [trailer, onTrailerActief])

  const eindeTrailer = () => setTrailerNr(nu => {
    const volgende = nu + 1
    return magTrailerStarten(restSeconden) && trailers[volgende] ? volgende : trailers.length
  })

  const nu = status ? STAPPEN.indexOf(status.fase as (typeof STAPPEN)[number]) : -1

  const uitleg = (stap: (typeof STAPPEN)[number], plek: number) => {
    const ontbrekend = status?.ontbrekend ?? 0
    const meting = (deel: number) => [totaal > 0 && `${gb(deel)} / ${gb(totaal)}`, snelheid > 0 && `${Math.round(snelheid / 1024 ** 2)} MB/s`, rest > 0 && `nog ${duur(rest)}`].filter(Boolean).join(' · ')
    if (stap === 'downloaden') {
      if (plek === nu) return [meting(gedaan), ontbrekend > 0 && `${ontbrekend} stukjes ontbreken`].filter(Boolean).join(' · ')
      return plek < nu && status?.grootte ? gb(status.grootte) : ''
    }
    if (stap === 'herstellen') {
      if (status?.fase === 'herstellen') return `${ontbrekend ? `${ontbrekend} stukjes · ` : ''}PAR2 herstellen`
      if (plek < nu) return ontbrekend ? 'hersteld' : 'niet nodig'
      if (status?.fase === 'downloaden') return ontbrekend ? `nodig: ${ontbrekend} stukjes ontbreken` : 'tot nu toe niet nodig (0 stukjes ontbreken)'
      return 'alleen als er stukjes ontbreken'
    }
    return stap === 'uitpakken' && plek === nu ? meting(gedaan) : ''
  }

  const transparantie = leesLaadschermTransparantie()
  return <section className={styles.wacht} style={{ '--wacht-achtergrond-alpha': 1 - transparantie / 100 } as CSSProperties}>
    {poster && <img className={styles.achtergrond} src={poster} alt="" />}
    <div className={styles.inhoud}>
      {poster && <img className={styles.poster} src={poster} alt="" onError={e => { e.currentTarget.style.display = 'none' }} />}
      <div className={styles.tekst}>
        <h2>{titel}</h2>
        <h3 role="status">{stil ? 'Afspelen mislukt' : 'Wordt voorbereid…'}</h3>
        {reden && <p className={styles.waarschuwing}><b>⚠ {/gecomprimeerd/i.test(reden) ? 'Archief is gecomprimeerd:' : reden}</b> {/gecomprimeerd/i.test(reden) && 'kan niet direct streamen. '}NZBstreamer downloadt hem eerst; daarna begint de film vanzelf.</p>}
        {laden && !status && <p>Laden… De eerste keer leest NZBstreamer de bestanden van de release. Dat kan tot een halve minuut duren.</p>}
        {trailer && <div className="my-3" aria-label="Bioscooptrailer">
          <p className="mb-2">{trailer.titel} · {trailer.soort}</p>
          <YouTubeTrailer id={trailer.youtube} titel={trailer.titel} onEinde={eindeTrailer} onFout={() => setTrailerNr(trailers.length)} />
          <button type="button" className="btn btn-sm btn-outline-light mt-2" onClick={() => setTrailerNr(trailers.length)}>Naar de film</button>
          <p className="small mt-2 mb-0">Trailer via YouTube. De volgende trailer start alleen als de wachttijd nog minstens twee minuten is.</p>
        </div>}
        {status && status.fase !== 'fout' && <ul className={styles.stappen}>
          {STAPPEN.map((stap, plek) => {
            const soort = plek < nu ? 'af' : plek === nu ? 'bezig' : 'later'
            return <li key={stap} className={styles[soort]}>
              <strong>{soort === 'af' ? '✔' : soort === 'bezig' ? '●' : '○'} {NAMEN[stap]}</strong>
              {uitleg(stap, plek) && <span> — {uitleg(stap, plek)}</span>}
              {soort === 'bezig' && totaal > 0 && <div className={styles.balk}><div style={{ width: `${status.procent}%` }} /></div>}
            </li>
          })}
        </ul>}
        {children}
      </div>
    </div>
  </section>
}
