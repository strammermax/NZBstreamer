import { ServerStatus } from './schermen/status/ServerStatus'
import { Posters } from './schermen/posters/Posters'
import { SpotDetail } from './schermen/detail/SpotDetail'
import { Instellingen } from './schermen/instellingen/Instellingen'
import { Plugins } from './schermen/plugins/Plugins'
import { Speler } from './schermen/speler/Speler'
import { NzbDetail } from './schermen/nzb/NzbDetail'
import { NzbKnop } from './schermen/nzb/NzbKnop'
import { Bibliotheek } from './schermen/bibliotheek/Bibliotheek'
import { useRoute } from './onderdelen/route'
import { useEffect } from 'react'
import styles from './App.module.css'

export default function App() {
  const route = useRoute()
  useEffect(() => {
    const drop = (e: DragEvent) => { if (e.dataTransfer?.files.length) { e.preventDefault(); window.dispatchEvent(new CustomEvent('nzb-drop', { detail: e.dataTransfer.files[0] })) } }
    const over = (e: DragEvent) => e.preventDefault()
    window.addEventListener('dragover', over); window.addEventListener('drop', drop)
    return () => { window.removeEventListener('dragover', over); window.removeEventListener('drop', drop) }
  }, [])
  if (route.scherm === 'speler' && route.los) return <main className={styles.app}><Speler releaseId={route.releaseId} standalone /></main>
  return (
    <div className={styles.app}>
      <header className={styles.kop}>
        <h1><a href="#/">NZBstreamer</a></h1>
        <div className={styles.kopActies}>
          <NzbKnop />
          <ServerStatus />
          <a className={styles.navlink} href="#/plugins" aria-current={route.scherm === 'plugins' ? 'page' : undefined}>Plugins</a>
          <a className={styles.navlink} href="#/bibliotheek" aria-current={route.scherm === 'bibliotheek' ? 'page' : undefined}>Bibliotheek</a>
          <a className={styles.instellingen} href="#/instellingen" aria-label="Instellingen" aria-current={route.scherm === 'instellingen' ? 'page' : undefined} title="Instellingen">
            <span aria-hidden="true">&#9881;</span>
          </a>
        </div>
      </header>
      {route.scherm === 'instellingen' && <Instellingen />}
      {route.scherm === 'plugins' && <Plugins />}
      {route.scherm === 'bibliotheek' && <Bibliotheek />}
      {route.scherm === 'posters' && <Posters poster={route.poster} />}
      {route.scherm === 'detail' && <SpotDetail id={route.id} groep={route.groep} versies={route.versies} melding={route.melding} />}
      {route.scherm === 'speler' && <Speler releaseId={route.releaseId} context={route.context} />}
      {route.scherm === 'nzb' && <NzbDetail id={route.id} />}
    </div>
  )
}
