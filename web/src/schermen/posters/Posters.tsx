import { useDeferredValue, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { FilmKaart, Sortering, Zoekvraag } from '../../api/typen'
import { grootte } from '../../onderdelen/opmaak'
import { ga } from '../../onderdelen/route'
import { CATEGORIEEN } from './categorieen'
import { Zijbalk } from './Zijbalk'
import { onthoudLijst } from '../../onderdelen/lijst'
import styles from './Posters.module.css'

// Zoekvraag blijft bewaard bij terug van detail (module-niveau, eenvoudig).
let bewaard: Zoekvraag = { sorteer: 'leeftijd', aflopend: true }

const datum = (iso: string) => new Date(iso).toLocaleString('nl-NL', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })

function Kaart({ f }: { f: FilmKaart }) {
  const open = () => ga(`/film/${encodeURIComponent(f.id)}`)
  return (
    <li className={styles.kaart}>
      <button className={styles.beeld} onClick={open} aria-label={f.titel}>
        <img src={f.poster} alt="" loading="lazy" />
      </button>
      <span className={styles.grootte}>{grootte(f.grootte)}</span>
      <div className={styles.onder}>
        <small className={styles.datum}>{datum(f.datum)}</small>
        <button className={styles.titel} onClick={open} tabIndex={-1}>{f.titel}</button>
        <div className={styles.regel}>
          <span className={styles.afzender}>{f.afzender}</span>
          <span className={styles.knoppen}>
            {f.kwaliteit && <span className={styles.kwaliteit}>{f.kwaliteit}</span>}
            <button className={styles.stream} onClick={open} title="Streamen" disabled={!f.beschikbaar}>▶</button>
          </span>
        </div>
      </div>
    </li>
  )
}

export function Posters() {
  const [vraag, zetVraag] = useState<Zoekvraag>(bewaard)
  const uitgesteld = useDeferredValue(vraag)
  const wijzig = (v: Zoekvraag) => { bewaard = v; zetVraag(v) }
  const { data, isPending, isError } = useQuery({ queryKey: ['films', uitgesteld], queryFn: () => api.films(uitgesteld) })
  if (data) onthoudLijst(data.map(f => f.id))
  const { data: recent } = useQuery({ queryKey: ['aantallen', 24], queryFn: () => api.aantallen(true) })

  return (
    <>
      <div className={styles.zoekbalk}>
        <input className={styles.zoek} type="search" placeholder="Zoek op titel…" aria-label="Zoekterm" defaultValue={vraag.tekst}
          onChange={e => wijzig({ ...vraag, tekst: e.target.value })} />
        <select aria-label="Sorteer op" value={vraag.sorteer} onChange={e => wijzig({ ...vraag, sorteer: e.target.value as Sortering })}>
          <option value="leeftijd">Nieuwste</option><option value="titel">Titel</option><option value="grootte">Grootte</option>
        </select>
        <select aria-label="Richting" value={vraag.aflopend === false ? 'op' : 'af'} onChange={e => wijzig({ ...vraag, aflopend: e.target.value === 'af' })}>
          <option value="af">Aflopend</option><option value="op">Oplopend</option>
        </select>
      </div>
      <div className={styles.recent}>
        <b>Laatste 24 uur:</b>
        {CATEGORIEEN.map(c => (
          <button key={c.id} onClick={() => wijzig({ ...vraag, categorie: c.id })}>
            {c.naam} <span className={styles.teller}>{recent?.[c.id] ?? '–'}</span>
          </button>
        ))}
      </div>
      <div className={styles.indeling}>
        <Zijbalk vraag={vraag} wijzig={wijzig} />
        <section className={styles.rechts}>
          {isPending && <p>Laden…</p>}
          {isError && <p role="alert">De spots konden niet geladen worden.</p>}
          {data?.length === 0 && <p>Niets gevonden.</p>}
          <ul className={styles.raster}>{data?.map(f => <Kaart key={f.id} f={f} />)}</ul>
        </section>
      </div>
    </>
  )
}
