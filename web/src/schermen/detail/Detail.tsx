import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { FilmDetail } from '../../api/typen'
import { grootte } from '../../onderdelen/opmaak'
import { ga } from '../../onderdelen/route'
import { buren } from '../../onderdelen/lijst'
import styles from './Detail.module.css'

type Tab = 'beschrijving' | 'bestanden' | 'nfo'
const datum = (iso: string) => new Date(iso).toLocaleString('nl-NL', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })

/** Platte tekst met klikbare http(s)-links (geen HTML uit de spot). */
function Tekst({ tekst }: { tekst: string }) {
  return <>{tekst.split(/(https?:\/\/[^\s]+)/g).map((deel, i) =>
    /^https?:\/\//.test(deel) ? <a key={i} href={deel} target="_blank" rel="noopener noreferrer">{deel}</a> : deel)}</>
}

function Wachtwoord({ ww }: { ww: string }) {
  const [gekopieerd, zet] = useState(false)
  return (
    <div className={styles.ww} role="note">
      <div><small>Wachtwoord</small><code>{ww}</code></div>
      <button onClick={() => navigator.clipboard?.writeText(ww).then(() => zet(true))}>{gekopieerd ? '✓ Gekopieerd' : 'Kopieer'}</button>
    </div>
  )
}

function Inhoud({ f }: { f: FilmDetail }) {
  const [tab, zetTab] = useState<Tab>('beschrijving')
  return (
    <div className={styles.inhoud}>
      <div className={styles.tabs} role="tablist">
        {(['beschrijving', 'bestanden', 'nfo'] as const).map(t => (
          <button key={t} role="tab" aria-selected={tab === t} className={tab === t ? styles.tabActief : undefined} onClick={() => zetTab(t)}>
            {t === 'beschrijving' ? 'Beschrijving' : t === 'bestanden' ? `Bestanden (${f.bestanden.length})` : 'NFO'}
          </button>
        ))}
        <span className={f.beschikbaar ? styles.compleet : styles.onvolledig}>{f.beschikbaar ? '✓ Compleet op Usenet' : '⚠ Niet compleet'}</span>
      </div>
      <div className={styles.paneel} role="tabpanel">
        {tab === 'beschrijving' && <>
          {f.wachtwoord && <Wachtwoord ww={f.wachtwoord} />}
          <p className={styles.tekst}><Tekst tekst={f.beschrijving ?? 'Geen beschrijving.'} /></p>
        </>}
        {tab === 'bestanden' && (
          <table className={styles.bestanden}>
            <tbody>{f.bestanden.map(b => <tr key={b.naam}><td>{b.naam}</td><td>{grootte(b.grootte)}</td></tr>)}</tbody>
          </table>
        )}
        {tab === 'nfo' && <pre className={styles.nfo}>{f.nfo ?? 'Geen NFO.'}</pre>}
      </div>
    </div>
  )
}

export function Detail({ id }: { id: string }) {
  const { data: f, isPending, isError } = useQuery({ queryKey: ['film', id], queryFn: () => api.film(id) })
  const [versie, zetVersie] = useState(0)
  const { vorige, volgende } = buren(id)
  const naar = (x?: string) => x && ga(`/film/${encodeURIComponent(x)}`)
  if (isPending) return <p className={styles.pagina}>Laden…</p>
  if (isError) return <p className={styles.pagina} role="alert">Deze spot is niet gevonden.</p>
  const release = f.releases[Math.min(versie, f.releases.length - 1)]

  return (
    <div className={styles.pagina}>
      <header className={styles.kop}>
        <span className={styles.label}>{f.categorie}</span>
        {f.imdb !== undefined && <span className={styles.label}>★ {f.imdb.toFixed(1)}</span>}
        <h2>{f.titel} {f.jaar && <span className={styles.jaar}>({f.jaar})</span>}</h2>
        <nav className={styles.bladeren}>
          <button disabled={!vorige} onClick={() => naar(vorige)}>◀ Vorige</button>
          <button disabled={!volgende} onClick={() => naar(volgende)}>Volgende ▶</button>
          <button aria-label="Sluiten" onClick={() => ga('/')}>✕</button>
        </nav>
      </header>

      {f.releases.length > 1 && (
        <div className={styles.versies}>
          <small>Versies</small>
          {f.releases.map((r, i) => (
            <button key={r.id} className={i === versie ? styles.versieActief : undefined} onClick={() => zetVersie(i)}>
              {r.kwaliteit} · {grootte(r.grootte)}
            </button>
          ))}
        </div>
      )}

      <div className={styles.meta}>
        <span>👤 {f.afzender}</span>
        <span>📦 {grootte(release.grootte)}</span>
        <span>📅 {datum(f.datum)}</span>
        <span>💬 {f.reacties} reacties</span>
        <button className={styles.afspelen} disabled={!f.beschikbaar} onClick={() => ga(`/afspelen/${encodeURIComponent(release.id)}`)}>▶ Afspelen</button>
      </div>

      <div className={styles.midden}>
        <img className={styles.poster} src={f.poster} alt="" />
        <Inhoud f={f} />
      </div>

      <footer className={styles.voet}>
        <button disabled={!vorige} onClick={() => naar(vorige)}>◀ Vorige</button>
        <button disabled={!volgende} onClick={() => naar(volgende)}>Volgende ▶</button>
        <span className={styles.ruimte} />
        <button className={styles.gevaar} title="Spots van deze afzender verbergen">Blokkeer afzender</button>
        <button title="NZB-bestand downloaden">⬇ NZB</button>
        <button title="Downloaden op de server">⬇ Downloaden</button>
      </footer>
    </div>
  )
}
