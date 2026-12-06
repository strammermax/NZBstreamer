import { useEffect, useRef, useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { api } from '../../api/client'
import { bewaarRecenteNzb, leesRecenteNzbs } from '../../api/recenteNzbs'
import { ga } from '../../onderdelen/route'
import styles from './Nzb.module.css'

export function NzbKnop() {
  const invoer = useRef<HTMLInputElement>(null)
  const [recent, setRecent] = useState(leesRecenteNzbs)
  const upload = useMutation({ mutationFn: api.nzbOpenen, onSuccess: (info, file) => {
    bewaarRecenteNzb({ id: info.id, naam: file.name }); setRecent(leesRecenteNzbs()); ga(`/nzb/${encodeURIComponent(info.id)}`)
  } })
  const open = (file?: File) => { if (!file) return; if (!file.name.toLowerCase().endsWith('.nzb')) { upload.reset(); return }
    upload.mutate(file)
  }
  useEffect(() => { const drop = (e: Event) => open((e as CustomEvent<File>).detail); window.addEventListener('nzb-drop', drop); return () => window.removeEventListener('nzb-drop', drop) })
  return <div className={styles.openWrap}>
    <button className={styles.openButton} onClick={() => invoer.current?.click()} disabled={upload.isPending}>📂 NZB openen</button>
    <input ref={invoer} hidden type="file" accept=".nzb,application/x-nzb" onChange={e => { open(e.target.files?.[0]); e.target.value = '' }} />
    {recent.length > 0 && <details className={styles.recent}><summary>Recent</summary>{recent.map(x => <a key={x.id} href={`#/nzb/${encodeURIComponent(x.id)}`}>{x.naam}</a>)}</details>}
    {upload.isError && <span role="alert" className={styles.fout}>{upload.error.message}</span>}
  </div>
}
