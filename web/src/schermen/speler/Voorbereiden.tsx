// Het wachtscherm vóór het afspelen, 1 op 1 naar onze eigen webspeler-plugin voor Start (movieserieswebspeler/speler.js).
import { useEffect, useState, type ReactNode } from 'react'
import type { DownloadStatus } from '../../api/typen'
import styles from './Speler.module.css'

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

export function Voorbereiden({ titel, poster, status, reden, laden, stil, children }: { titel: string; poster?: string; status: DownloadStatus | null; reden: string; laden: boolean; stil: boolean; children?: ReactNode }) {
  const lokaalGemeten = useSnelheid(status?.fase, status?.gedaan ?? 0)
  const snelheid = status?.snelheid && status.snelheid > 0 ? status.snelheid : lokaalGemeten
  const nu = status ? STAPPEN.indexOf(status.fase as (typeof STAPPEN)[number]) : -1
  const gedaan = status?.gedaan ?? 0
  const totaal = status?.totaal ?? 0
  const rest = status?.restSeconden ?? (snelheid > 0 ? Math.ceil((totaal - gedaan) / snelheid) : 0)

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

  return <section className={styles.wacht}>
    {poster && <img className={styles.achtergrond} src={poster} alt="" />}
    <div className={styles.inhoud}>
      {poster && <img className={styles.poster} src={poster} alt="" onError={e => { e.currentTarget.style.display = 'none' }} />}
      <div className={styles.tekst}>
        <h2>{titel}</h2>
        <h3 role="status">{stil ? 'Afspelen mislukt' : 'Wordt voorbereid…'}</h3>
        {reden && <p className={styles.waarschuwing}><b>⚠ {/gecomprimeerd/i.test(reden) ? 'Archief is gecomprimeerd:' : reden}</b> {/gecomprimeerd/i.test(reden) && 'kan niet direct streamen. '}NZBstreamer downloadt hem eerst; daarna begint de film vanzelf.</p>}
        {laden && !status && <p>Laden… De eerste keer leest NZBstreamer de bestanden van de release. Dat kan tot een halve minuut duren.</p>}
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
