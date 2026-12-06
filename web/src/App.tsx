import { ServerStatus } from './schermen/status/ServerStatus'
import styles from './App.module.css'

export default function App() {
  return (
    <div className={styles.app}>
      <header className={styles.kop}>
        <h1>NZBstreamer</h1>
        <ServerStatus />
      </header>
      <main className={styles.inhoud}>
        <p>Zoeken, spots en de speler komen hier.</p>
      </main>
    </div>
  )
}
