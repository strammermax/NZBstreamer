import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../api/client'
import type { FilmDetail } from '../../api/typen'
import { grootte } from '../../onderdelen/opmaak'
import { ga } from '../../onderdelen/route'
import { buren } from '../../onderdelen/lijst'
import { useLijst, wissel } from '../../onderdelen/voorkeuren'
import { Reacties } from './Reacties'
import { MeerZoalsDit, Muziek, Spel, Trailer } from './Extra'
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
          {(f.regisseur || f.cast?.length) && <dl className={styles.mensen}>
            {f.regisseur && <><dt>Regie</dt><dd>{f.regisseur}</dd></>}
            {f.cast?.length ? <><dt>Cast</dt><dd>{f.cast.join(', ')}</dd></> : null}
          </dl>}
          <p className={styles.tekst}><Tekst tekst={f.beschrijving ?? 'Geen beschrijving.'} /></p>
        </>}
        {tab === 'bestanden' && (
          <table className={styles.bestanden}>
            <tbody>{f.bestanden.map(b => (
              <tr key={b.naam}><td>📄 {b.naam}</td><td>{grootte(b.grootte)}</td>
                <td><a href={api.nzbUrl(f.id, b.naam)} title="Download losse NZB van dit bestand">NZB</a></td></tr>))}</tbody>
          </table>
        )}
        {tab === 'nfo' && <pre className={styles.nfo}>{f.nfo ?? 'Geen NFO.'}</pre>}
      </div>
    </div>
  )
}

export function Detail({ id }: { id: string }) {
  const qc = useQueryClient()
  const { data: f, isPending, isError } = useQuery({ queryKey: ['film', id], queryFn: () => api.film(id) })
  const [versieVan, zetVersieVan] = useState({ id, i: 0 })
  const versie = versieVan.id === id ? versieVan.i : 0
  const { vorige, volgende } = buren(id)
  const watchlist = useLijst('watchlist')
  const favorieten = useLijst('favorieten')
  const [, zetBlokVersie] = useState(0)
  const naar = (x?: string) => { if (x) ga(`/film/${encodeURIComponent(x)}`) }
  const sab = useMutation({ mutationFn: () => api.naarSab(id), onSuccess: () => qc.invalidateQueries({ queryKey: ['film', id] }) })

  useEffect(() => { window.scrollTo?.(0, 0) }, [id])
  useEffect(() => {   // buren alvast laden
    for (const x of [vorige, volgende]) if (x) qc.prefetchQuery({ queryKey: ['film', x], queryFn: () => api.film(x) })
  }, [qc, vorige, volgende])
  useEffect(() => {   // toetsen: Esc sluit, pijlen bladeren (niet tijdens typen)
    const toets = (e: KeyboardEvent) => {
      if ((e.target as HTMLElement)?.closest?.('input, textarea')) return
      if (e.key === 'Escape') ga('/')
      else if (e.key === 'ArrowLeft' && vorige) ga(`/film/${encodeURIComponent(vorige)}`)
      else if (e.key === 'ArrowRight' && volgende) ga(`/film/${encodeURIComponent(volgende)}`)
    }
    window.addEventListener('keydown', toets)
    return () => window.removeEventListener('keydown', toets)
  }, [vorige, volgende])

  if (isPending) return <p className={styles.pagina}>Laden…</p>
  if (isError) return <p className={styles.pagina} role="alert">Deze spot is niet gevonden.</p>
  const release = f.releases[Math.min(versie, f.releases.length - 1)]
  const opWatchlist = watchlist.includes(f.id)
  const favoriet = favorieten.includes(f.afzender)
  const geblokkeerd = api.isGeblokkeerd(f.afzender)
  const blokkeer = () => api.blokkeer(f.afzender, !geblokkeerd).then(() => zetBlokVersie(v => v + 1))

  return (
    <div className={styles.pagina}>
      <header className={styles.kop}>
        <span className={styles.label}>{f.categorie}</span>
        {f.imdb !== undefined && <span className={styles.label} title="IMDb-waardering">★ {f.imdb.toFixed(1)}{f.imdbStemmen ? ` (${f.imdbStemmen.toLocaleString('nl-NL')})` : ''}</span>}
        <a className={styles.label} href="#reacties" title="Naar de reacties">💬 {f.reactieLijst.length}</a>
        {f.naarSab && <span className={`${styles.label} ${styles.ok}`}>✓ Naar SAB verzonden</span>}
        <h2>{f.titel} {f.jaar && <span className={styles.jaar}>({f.jaar})</span>}</h2>
        <nav className={styles.bladeren}>
          <button aria-label={opWatchlist ? 'Van watchlist verwijderen' : 'Aan watchlist toevoegen'} aria-pressed={opWatchlist} title="Watchlist" onClick={() => wissel('watchlist', f.id)}>{opWatchlist ? '⭐' : '☆'}</button>
          <button disabled={!vorige} onClick={() => naar(vorige)}>◀ Vorige</button>
          <button disabled={!volgende} onClick={() => naar(volgende)}>Volgende ▶</button>
          <button aria-label="Sluiten" title="Sluiten (Esc)" onClick={() => ga('/')}>✕</button>
        </nav>
      </header>

      {f.releases.length > 1 && (
        <div className={styles.versies}>
          <small>Versies</small>
          {f.releases.map((r, i) => (
            <button key={r.id} title={r.naam} className={i === versie ? styles.versieActief : undefined} onClick={() => zetVersieVan({ id, i })}>
              {r.kwaliteit} · {grootte(r.grootte)}
            </button>
          ))}
        </div>
      )}

      <div className={styles.meta}>
        <span>👤 {f.afzender} <button className={styles.klein} aria-label={favoriet ? 'Afzender uit favorieten verwijderen' : 'Afzender aan favorieten toevoegen'} aria-pressed={favoriet} title="Favoriete afzender aan/uit" onClick={() => wissel('favorieten', f.afzender)}>{favoriet ? '💖' : '🤍'}</button></span>
        <span>📦 {grootte(release.grootte)}</span>
        <span>📅 {datum(f.datum)}</span>
        {f.duurMin && <span>⏱ {f.duurMin} min</span>}
        {f.genres.length > 0 && <span>🏷 {f.genres.join(', ')}</span>}
        {f.trailerYoutube && <Trailer key={f.id} yt={f.trailerYoutube} />}
        <button className={styles.afspelen} disabled={!f.beschikbaar} onClick={() => ga(`/afspelen/${encodeURIComponent(release.id)}`)}>▶ Afspelen</button>
      </div>

      <div className={styles.midden}>
        <a href={f.poster} target="_blank" rel="noopener noreferrer" title="Volledige afbeelding in nieuw tabblad"><img className={styles.poster} src={f.poster} alt="" /></a>
        <Inhoud key={f.id} f={f} />
      </div>

      {f.muziek && <Muziek nummers={f.muziek.nummers} />}
      {f.spel && <Spel spel={f.spel} />}
      <Reacties key={f.id} id={f.id} lijst={f.reactieLijst} />
      <MeerZoalsDit lijst={f.meerZoalsDit} />

      <footer className={styles.voet}>
        <button disabled={!vorige} onClick={() => naar(vorige)}>◀ Vorige</button>
        <button disabled={!volgende} onClick={() => naar(volgende)}>Volgende ▶</button>
        <a className={styles.knopLink} href="#reacties">💬 Naar reactievak</a>
        <span className={styles.ruimte} />
        <button className={styles.gevaar} onClick={blokkeer}>{geblokkeerd ? 'Deblokkeer afzender' : 'Blokkeer afzender'}</button>
        <a className={styles.knopLink} href={api.nzbUrl(f.id)} title="NZB-bestand downloaden">⬇ NZB</a>
        <button title="Download via SABnzbd" disabled={sab.isPending} onClick={() => sab.mutate()}>{f.naarSab ? '✓ SAB' : '⬇ SAB'}</button>
        <button title="Direct downloaden op de server (zonder SABnzbd)">⬇ Direct</button>
      </footer>
    </div>
  )
}
