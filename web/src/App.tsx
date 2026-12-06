import { ServerStatus } from './schermen/status/ServerStatus'
import { Posters } from './schermen/posters/Posters'
import { Detail } from './schermen/detail/Detail'
import { Speler } from './schermen/speler/Speler'
import { useRoute } from './onderdelen/route'
import styles from './App.module.css'

export default function App() {
  const route = useRoute()
  return (
    <div className={styles.app}>
      <header className={styles.kop}>
        <h1><a href="#/">NZBstreamer</a></h1>
        <ServerStatus />
      </header>
      {route.scherm === 'posters' && <Posters />}
      {route.scherm === 'detail' && <Detail id={route.id} />}
      {route.scherm === 'speler' && <Speler releaseId={route.releaseId} />}
    </div>
  )
}
