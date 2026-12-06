import { useState } from 'react'
import { api } from '../../api/client'
import styles from './Speler.module.css'

export function Speler({ releaseId }: { releaseId: string }) {
  const [laden, setLaden] = useState(true)
  const [fout, setFout] = useState('')
  const url = api.streamUrl(releaseId)
  const kopieer = async () => { const volledig = `${location.origin}${url}`; try { await navigator.clipboard.writeText(volledig); setFout('Stream-URL gekopieerd: ' + volledig) } catch { setFout(volledig) } }
  const videoFout = async () => {
    try { const r = await fetch(url, { headers: { Range: 'bytes=0-0' } }); const d = await r.json(); setFout(d.melding || 'Je browser kan dit formaat niet afspelen — gebruik Open in VLC.') }
    catch { setFout('Je browser kan dit formaat niet afspelen — gebruik Open in VLC.') }
    setLaden(false)
  }
  return (
    <div className={styles.pagina}>
      <button className={styles.terug} onClick={() => history.back()}>← Terug</button>
      <button className={styles.terug} onClick={() => void kopieer()}>Open in VLC · kopieer stream-URL</button>
      {laden && <p role="status">Laden…</p>}
      {fout && <p role="alert">{fout} {fout.includes('newsserver') && <a href="#/instellingen">Naar instellingen</a>}</p>}
      <video className={styles.video} src={url} controls autoPlay onCanPlay={() => setLaden(false)} onError={() => void videoFout()} />
    </div>
  )
}
