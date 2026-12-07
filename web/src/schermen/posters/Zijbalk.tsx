import type { Categorie } from '../../api/typen'
import { CATEGORIEEN } from './categorieen'
import styles from './Posters.module.css'

export type ZoekvraagUi = { tekst?: string; veld?: 'alles' | 'titel' | 'spotter' | 'jaar'; categorie?: Categorie | 'nieuw' | 'laatste24'; subfilters?: string[]; bewaard?: boolean; sorteer?: 'datum' | 'titel' | 'grootte' | 'afzender' | 'score'; oplopend?: boolean }
interface Props { vraag: ZoekvraagUi; wijzig: (v: ZoekvraagUi) => void; categorieen?: typeof CATEGORIEEN }

export function Zijbalk({ vraag, wijzig, categorieen = CATEGORIEEN }: Props) {
  const knop = (id: ZoekvraagUi['categorie'], naam: string, icoon: string, n?: number) => (
    <button key={naam} className={vraag.categorie === id ? styles.actief : undefined}
      aria-pressed={vraag.categorie === id} onClick={() => wijzig({ ...vraag, categorie: id, subfilters: [] })}>
      <span className={styles.icoon} aria-hidden>{icoon}</span>
      <span className={styles.catNaam}>{naam}</span>
      {n !== undefined && <span className={styles.teller}>{n}</span>}
    </button>
  )
  return (
    <aside className={styles.zijbalk}>
      <h2 className={styles.kopje}>Categorieën</h2>
      <nav className={styles.categorieen}>
        {knop(undefined, 'Alles', '🌐')}
        {categorieen.map(c => knop(c.id as Categorie, c.naam, c.icoon))}
      </nav>
    </aside>
  )
}
