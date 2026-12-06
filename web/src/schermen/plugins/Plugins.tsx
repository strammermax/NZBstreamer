import { useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from './Plugins.module.css'

export function Plugins() {
  const server = useQuery({ queryKey: ['gezondheid'], queryFn: api.gezondheid, retry: false, refetchOnWindowFocus: false })
  const plugins = useQuery({ queryKey: ['plugins'], queryFn: api.plugins, retry: false, refetchOnWindowFocus: false })

  return (
    <main className={styles.scherm}>
      <h2>Plugins</h2>
      <p className={styles.server} role={server.isError ? 'alert' : 'status'}>
        {server.isPending ? 'Serverstatus laden…' : server.isError ? 'Server niet bereikbaar' : `Server: versie ${server.data.versie}`}
      </p>
      {plugins.isPending && <p role="status">Plugins laden…</p>}
      {plugins.isError && <p role="alert">De pluginlijst kon niet worden geladen.</p>}
      {plugins.data?.length === 0 && <p className={styles.leeg}>
        Nog geen plugins. Zet een map met <code>plugin.json</code> in <code>data/plugins/</code>. Lees de <a href="docs/plugins.md">uitleg over plugins</a>.
      </p>}
      {plugins.data && plugins.data.length > 0 && <ul className={styles.lijst}>
        {plugins.data.map(plugin => <li key={plugin.id} className={styles.plugin}>
          <div className={styles.kop}><h3>{plugin.naam}</h3><span>Versie {plugin.versie}</span></div>
          {plugin.omschrijving && <p>{plugin.omschrijving}</p>}
          {plugin.gebeurtenissen && plugin.gebeurtenissen.length > 0 && <ul className={styles.labels} aria-label={`Gebeurtenissen voor ${plugin.naam}`}>
            {plugin.gebeurtenissen.map(gebeurtenis => <li key={gebeurtenis}>{gebeurtenis}</li>)}
          </ul>}
        </li>)}
      </ul>}
    </main>
  )
}
