import { ServerStatus } from './schermen/status/ServerStatus'
import { StatusOverzicht } from './schermen/status/ServerStatus'
import { Posters } from './schermen/posters/Posters'
import { SpotDetail } from './schermen/detail/SpotDetail'
import { Instellingen } from './schermen/instellingen/Instellingen'
import { Plugins } from './schermen/plugins/Plugins'
import { Speler } from './schermen/speler/Speler'
import { NzbDetail } from './schermen/nzb/NzbDetail'
import { NzbKnop } from './schermen/nzb/NzbKnop'
import { Bibliotheek } from './schermen/bibliotheek/Bibliotheek'
import { Downloads } from './schermen/downloads/Downloads'
import { useRoute } from './onderdelen/route'
import { useEffect, useRef, useState } from 'react'
import styles from './App.module.css'
import Sidenav from './sa/layouts/sidenav'
import Topbar from './sa/layouts/topbar'
import Footer from './sa/layouts/Footer'
import { useDialoogFocus } from './onderdelen/useDialoogFocus'

function SneltoetsHulp({ sluiten }: { sluiten: () => void }) {
  const dialoog = useRef<HTMLElement | null>(null)
  useDialoogFocus(dialoog, sluiten)
  return <div className={styles.hulpAchtergrond} onMouseDown={e => { if (e.target === e.currentTarget) sluiten() }}>
    <section ref={dialoog} className={styles.hulp} role="dialog" aria-modal="true" aria-labelledby="sneltoets-titel" tabIndex={-1}>
      <h2 id="sneltoets-titel">Sneltoetsen</h2>
      <button type="button" aria-label="Sneltoetshulp sluiten" onClick={sluiten}>Sluiten</button>
      <h3>Speler</h3>
      <ul><li>Spatie of K: pauze</li><li>← / →: 10 seconden; J / L: 30 seconden</li><li>↑ / ↓: volume</li><li>M: dempen, F: volledig scherm, C: ondertitels</li></ul>
      <h3>Posters</h3>
      <ul><li>/: zoeken</li><li>Escape: zoekveld leegmaken of sluiten</li><li>Pijltjes: kaarten doorlopen; Enter: openen</li></ul>
    </section>
  </div>
}

export default function App() {
  const route = useRoute()
  const [hulpOpen, setHulpOpen] = useState(false)
  const [compact, setCompact] = useState(false)
  const [menuOpen, setMenuOpen] = useState(false)
  const [nieuweVersie, setNieuweVersie] = useState(false)
  const versieVernieuwd = useRef(false)
  useEffect(() => {
    const media = window.matchMedia?.('(max-width: 991.98px)')
    if (!media) return
    const wijzig = () => { setCompact(media.matches); if (!media.matches) setMenuOpen(false) }
    wijzig()
    media.addEventListener?.('change', wijzig)
    return () => media.removeEventListener?.('change', wijzig)
  }, [])
  useEffect(() => {
    if (!import.meta.env.PROD || !('serviceWorker' in navigator)) return
    let registratie: ServiceWorkerRegistration | undefined
    const klaar = (worker?: ServiceWorker | null) => {
      if (worker?.state === 'installed' && navigator.serviceWorker.controller) setNieuweVersie(true)
    }
    const update = () => { if (registratie?.waiting && navigator.serviceWorker.controller) setNieuweVersie(true) }
    const gevonden = () => {
      const worker = registratie?.installing
      worker?.addEventListener('statechange', () => klaar(worker))
    }
    const controller = () => { if (versieVernieuwd.current) window.location.reload() }
    void navigator.serviceWorker.register('/sw.js').then(reg => {
      registratie = reg
      update()
      reg.addEventListener('updatefound', gevonden)
    }).catch(() => {})
    navigator.serviceWorker.addEventListener('controllerchange', controller)
    return () => { registratie?.removeEventListener('updatefound', gevonden); navigator.serviceWorker.removeEventListener('controllerchange', controller) }
  }, [])
  useEffect(() => {
    const toets = (event: KeyboardEvent) => {
      const doel = event.target instanceof HTMLElement ? event.target : null
      if (doel?.closest('input, textarea, select, [contenteditable="true"], [role="dialog"]')) return
      if (event.key === '?') { event.preventDefault(); setHulpOpen(true) }
    }
    window.addEventListener('keydown', toets)
    return () => window.removeEventListener('keydown', toets)
  }, [])
  useEffect(() => {
    const drop = (e: DragEvent) => { if (e.dataTransfer?.files.length) { e.preventDefault(); window.dispatchEvent(new CustomEvent('nzb-drop', { detail: e.dataTransfer.files[0] })) } }
    const over = (e: DragEvent) => e.preventDefault()
    window.addEventListener('dragover', over); window.addEventListener('drop', drop)
    return () => { window.removeEventListener('dragover', over); window.removeEventListener('drop', drop) }
  }, [])
  if (route.scherm === 'speler' && route.los) return <main className={styles.standalone}><Speler releaseId={route.releaseId} standalone bestand={route.bestand} /></main>
  const pagina = ({ posters: 'Spots', detail: 'Spots', nzb: 'NZB', speler: 'Speler', bibliotheek: 'Bibliotheek', downloads: 'Downloads', status: 'Overzicht', plugins: 'Plugins', instellingen: 'Instellingen' } as Record<string, string>)[route.scherm]
  return (
    <div className={`app-wrap ${menuOpen ? 'app-mobile-menu-open' : ''}`}>
      <Topbar titel={pagina} menuKnop={compact && <button type="button" className={`mobile-menu-icon me-2 ${styles.menuKnop}`} aria-label={menuOpen ? 'Navigatiemenu sluiten' : 'Navigatiemenu openen'} aria-expanded={menuOpen} aria-controls="hoofdnavigatie" onClick={() => setMenuOpen(open => !open)}>
        <svg className="sa-icon" aria-hidden="true"><use href="/icons/sprite.svg#menu" /></svg>
      </button>}>
        <div className={styles.headerActions}>
          <NzbKnop />
          <ServerStatus />
          <button type="button" className={`btn btn-system ${styles.hulpKnop}`} aria-label="Sneltoetshulp openen" title="Sneltoetsen (?)" onClick={() => setHulpOpen(true)}>?</button>
          <a className={`btn btn-system ${styles.instellingen}`} href="#/instellingen" aria-label="Instellingen" aria-current={route.scherm === 'instellingen' ? 'page' : undefined} title="Instellingen">
            <svg className="sa-icon" aria-hidden="true"><use href="/icons/sprite.svg#settings" /></svg>
          </a>
        </div>
      </Topbar>
      {(!compact || menuOpen) && <Sidenav onKies={() => setMenuOpen(false)} />}
      <main className="app-body">
        <div className="app-content"><div className={`content-wrapper ${styles.content}`}><div className="main-content">
          {route.scherm === 'instellingen' && <Instellingen />}
          {route.scherm === 'plugins' && <Plugins id={route.id} />}
          {route.scherm === 'bibliotheek' && <Bibliotheek />}
          {route.scherm === 'downloads' && <Downloads />}
          {route.scherm === 'status' && <StatusOverzicht />}
          {route.scherm === 'posters' && <Posters poster={route.poster} />}
          {route.scherm === 'detail' && <SpotDetail id={route.id} groep={route.groep} versies={route.versies} melding={route.melding} />}
          {route.scherm === 'speler' && <Speler releaseId={route.releaseId} context={route.context} bestand={route.bestand} />}
          {route.scherm === 'nzb' && <NzbDetail id={route.id} />}
        </div></div></div>
        <Footer />
      </main>
      <div className={`backdrop sidenav-backdrop ${styles.backdrop}`} aria-hidden="true" data-toggleclass="app-mobile-menu-open" onClick={() => setMenuOpen(false)} />
      {nieuweVersie && <div className={styles.pwaBanner} role="status"><span>Nieuwe versie beschikbaar</span><button type="button" onClick={() => { versieVernieuwd.current = true; navigator.serviceWorker.controller?.postMessage({ type: 'SKIP_WAITING' }) }}>Nieuwe versie — vernieuwen</button></div>}
      {hulpOpen && <SneltoetsHulp sluiten={() => setHulpOpen(false)} />}
    </div>
  )
}
