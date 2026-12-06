import { ServerStatus } from './schermen/status/ServerStatus'
import { Posters } from './schermen/posters/Posters'
import { Detail } from './schermen/detail/Detail'
import { Instellingen } from './schermen/instellingen/Instellingen'
import { Speler } from './schermen/speler/Speler'
import { useRoute } from './onderdelen/route'
import styles from './App.module.css'

export default function App() {
  const route = useRoute()
  return (
    <div className={styles.app}>
      <header className={styles.kop}>
        <h1><a href="#/">NZBstreamer</a></h1>
        <div className={styles.kopActies}>
          <ServerStatus />
          <a className={styles.instellingen} href="#/instellingen" aria-label="Instellingen" aria-current={route.scherm === 'instellingen' ? 'page' : undefined} title="Instellingen">
            <span aria-hidden="true">&#9881;</span>
          </a>
        </div>
      </header>
      {route.scherm === 'instellingen' && <Instellingen />}
      {route.scherm === 'posters' && <Posters />}
      {route.scherm === 'detail' && <Detail id={route.id} />}
      {route.scherm === 'speler' && <Speler releaseId={route.releaseId} />}
    </div>
  )
}
