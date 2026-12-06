import { useEffect, useState, type FormEvent } from 'react'
import { api } from '../../api/client'
import type { StreamMelding } from '../../api/typen'
import styles from './Speler.module.css'

export function Speler({ releaseId }: { releaseId: string }) {
  const [laden, setLaden] = useState(true)
  const [fout, setFout] = useState('')
  const [wachtwoordNodig, setWachtwoordNodig] = useState(false)
  const [wachtwoordInvoer, setWachtwoordInvoer] = useState('')
  const [wachtwoord, setWachtwoord] = useState('')
  const [nzbBevatWachtwoord, setNzbBevatWachtwoord] = useState(false)
  const url = api.streamUrl(releaseId, wachtwoord || undefined)

  useEffect(() => {
    let actief = true
    void api.nzb(releaseId).then(info => {
      if (actief) setNzbBevatWachtwoord(info.wachtwoord)
    }).catch(() => {})
    return () => { actief = false }
  }, [releaseId])

  const kopieer = async () => { const volledig = `${location.origin}${url}`; try { await navigator.clipboard.writeText(volledig); setFout('Stream-URL gekopieerd: ' + volledig) } catch { setFout(volledig) } }
  const videoFout = async () => {
    try {
      const r = await fetch(url, { headers: { Range: 'bytes=0-0' } })
      const d = await r.json() as StreamMelding
      if (d.wachtwoordNodig) {
        setWachtwoordNodig(true)
        setFout(d.melding || 'Dit archief heeft een wachtwoord.')
        setWachtwoordInvoer('')
      } else setFout(d.melding || 'Je browser kan dit formaat niet afspelen — gebruik Open in VLC.')
    }
    catch { setFout('Je browser kan dit formaat niet afspelen — gebruik Open in VLC.') }
    setLaden(false)
  }
  const probeerWachtwoord = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    if (!wachtwoordInvoer.trim()) return
    setFout('')
    setWachtwoordNodig(false)
    setLaden(true)
    setWachtwoord(wachtwoordInvoer)
  }
  return (
    <div className={styles.pagina}>
      <button className={styles.terug} onClick={() => history.back()}>← Terug</button>
      <button className={styles.terug} onClick={() => void kopieer()}>Open in VLC · kopieer stream-URL</button>
      {nzbBevatWachtwoord && <p role="status">Deze NZB bevat een wachtwoord; de server probeert dat eerst automatisch.</p>}
      {laden && <p role="status">Laden…</p>}
      {fout && <p role="alert">{fout} {fout.includes('newsserver') && <a href="#/instellingen">Naar instellingen</a>}</p>}
      {wachtwoordNodig && <form className={styles.wachtwoord} onSubmit={probeerWachtwoord}>
        <label htmlFor="rar-wachtwoord">Dit archief heeft een wachtwoord. Vul het in om opnieuw te proberen.</label>
        <input id="rar-wachtwoord" type="password" autoComplete="current-password" value={wachtwoordInvoer}
          onChange={e => setWachtwoordInvoer(e.target.value)} autoFocus />
        <button type="submit" disabled={!wachtwoordInvoer.trim()}>Afspelen</button>
      </form>}
      <video key={url} className={styles.video} src={url} controls autoPlay onCanPlay={() => setLaden(false)} onError={() => void videoFout()} />
    </div>
  )
}
