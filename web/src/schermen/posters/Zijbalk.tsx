import type { Categorie, Zoekvraag } from '../../api/typen'
import { CATEGORIEEN } from './categorieen'
import styles from './Posters.module.css'

interface Props { vraag: Zoekvraag; wijzig: (v: Zoekvraag) => void; categorieen?: typeof CATEGORIEEN }

export function Zijbalk({ vraag, wijzig, categorieen = CATEGORIEEN }: Props) {
  const knop = (id: Zoekvraag['categorie'], naam: string, icoon: string, n?: number) => (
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
