import { useState } from 'react'
import type { FilmDetail, FilmKaart } from '../../../api/typen'
import { ga } from '../../../onderdelen/route'
import styles from './Detail.module.css'

const mmss = (s: number) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`

export function Trailer({ yt }: { yt: string }) {
  const [aan, zetAan] = useState(false)
  if (!aan) return <button onClick={() => zetAan(true)}>🎬 Trailer</button>
  return (
    <div className={styles.trailer}>
      <iframe title="Trailer" src={`https://www.youtube-nocookie.com/embed/${encodeURIComponent(yt)}?autoplay=1`} allow="autoplay; fullscreen" allowFullScreen />
      <div><a href={`https://www.youtube.com/watch?v=${encodeURIComponent(yt)}`} target="_blank" rel="noopener noreferrer">Op YouTube openen</a>
        <button onClick={() => zetAan(false)}>Sluiten</button></div>
    </div>
  )
}

export function Muziek({ nummers }: { nummers: NonNullable<FilmDetail['muziek']>['nummers'] }) {
  return (
    <section className={styles.blok}>
      <h3>🎵 Nummers</h3>
      <ol className={styles.nummers}>{nummers.map(n => (
        <li key={n.nr}><span>{n.titel}</span><small>{mmss(n.duurSec)}</small>
          {n.fragment ? <audio controls preload="none" src={n.fragment} /> : null}</li>))}</ol>
    </section>
  )
}

export function Spel({ spel }: { spel: NonNullable<FilmDetail['spel']> }) {
  const [i, zetI] = useState(0)
  return (
    <section className={styles.blok}>
      <h3>🎮 Steam <span className={styles.label}>👍 {spel.steamScore}% · {spel.steamStemmen.toLocaleString('nl-NL')} stemmen</span></h3>
      <div className={styles.galerij}>
        <button aria-label="Vorige afbeelding" onClick={() => zetI((i + spel.afbeeldingen.length - 1) % spel.afbeeldingen.length)}>◀</button>
        <img src={spel.afbeeldingen[i]} alt={`Afbeelding ${i + 1}`} />
        <button aria-label="Volgende afbeelding" onClick={() => zetI((i + 1) % spel.afbeeldingen.length)}>▶</button>
      </div>
      <a href={spel.steamUrl} target="_blank" rel="noopener noreferrer">Bekijk op Steam</a>
    </section>
  )
}

export function MeerZoalsDit({ lijst }: { lijst: FilmKaart[] }) {
  if (!lijst.length) return null
  return (
    <section className={styles.blok}>
      <h3>Meer zoals dit</h3>
      <div className={styles.meer}>{lijst.map(f => (
        <button key={f.id} className={styles.meerKaart} onClick={() => ga(`/film/${encodeURIComponent(f.id)}`)}>
          <img src={f.poster} alt="" /><span>{f.titel}</span></button>))}</div>
    </section>
  )
}
