import { useState, useRef } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { api } from '../../../api/client'
import type { Reactie } from '../../../api/typen'
import styles from './Detail.module.css'

const MAX_REGELS = 20
const kopieer = (t: string) => navigator.clipboard?.writeText(t)

/** Tekst met citaten ("> ...") als blok; geen HTML uit Usenet. */
function Inhoud({ tekst }: { tekst: string }) {
  const blokken: { citaat: boolean; regels: string[] }[] = []
  for (const r of tekst.split('\n')) {
    const citaat = r.startsWith('>')
    const laatste = blokken.at(-1)
    if (laatste?.citaat === citaat) laatste.regels.push(citaat ? r.replace(/^>\s?/, '') : r)
    else blokken.push({ citaat, regels: [citaat ? r.replace(/^>\s?/, '') : r] })
  }
  return <>{blokken.map((b, i) => b.citaat
    ? <blockquote key={i} className={styles.citaat}>{b.regels.join('\n')}</blockquote>
    : <span key={i}>{b.regels.join('\n')}{i < blokken.length - 1 ? '\n' : ''}</span>)}</>
}

function Item({ r, onCiteer }: { r: Reactie; onCiteer: (r: Reactie) => void }) {
  const regels = r.tekst.split('\n').length
  const [open, zetOpen] = useState(false)
  const lang = regels > MAX_REGELS
  return (
    <li className={styles.reactie} data-jij={r.jij || undefined}>
      <div className={styles.reactieKop}>
        <strong>{r.jij ? '⭐' : '👤'} {r.afzender}</strong>
        <small>{new Date(r.datum).toLocaleString('nl-NL')}</small>
        <span className={styles.ruimte} />
        <button onClick={() => onCiteer(r)}>💬 Citeer</button>
        <button onClick={() => kopieer(r.afzender)}>📋 Naam</button>
        <button onClick={() => kopieer(r.tekst)}>📝 Reactie</button>
      </div>
      <div className={styles.tekst} style={lang && !open ? { maxHeight: `${MAX_REGELS * 1.55}em`, overflow: 'hidden' } : undefined}>
        <Inhoud tekst={r.tekst} />
      </div>
      {lang && <button className={styles.link} onClick={() => zetOpen(!open)}>
        {open ? '▲ Reactie inklappen' : `▼ Toon volledige reactie (nog ${regels - MAX_REGELS} regels)`}</button>}
    </li>
  )
}

export function Reacties({ id, lijst }: { id: string; lijst: Reactie[] }) {
  const qc = useQueryClient()
  const [tekst, zetTekst] = useState('')
  const vak = useRef<HTMLTextAreaElement>(null)
  const plaats = useMutation({
    mutationFn: () => api.plaatsReactie(id, tekst.trim()),
    onSuccess: async () => { zetTekst(''); await qc.invalidateQueries({ queryKey: ['film', id] }) },
  })
  const citeer = (r: Reactie) => {
    zetTekst(t => `${t}${r.afzender} schreef:\n${r.tekst.split('\n').map(x => `> ${x}`).join('\n')}\n`)
    vak.current?.scrollIntoView?.({ block: 'center' }); vak.current?.focus()
  }
  return (
    <section className={styles.reacties} id="reacties">
      <h3>💬 Reacties ({lijst.length})</h3>
      {lijst.length === 0 ? <p className={styles.stil}>Nog geen reacties.</p> :
        <ul>{lijst.map(r => <Item key={r.id} r={r} onCiteer={citeer} />)}</ul>}
      <form onSubmit={e => { e.preventDefault(); if (tekst.trim()) plaats.mutate() }} className={styles.plaats}>
        <textarea ref={vak} aria-label="Reactie" rows={4} value={tekst} onChange={e => zetTekst(e.target.value)} placeholder="Schrijf een reactie…" />
        <div><button type="submit" disabled={!tekst.trim() || plaats.isPending}>{plaats.isPending ? 'Plaatsen…' : 'Plaatsen'}</button>
          {plaats.isError && <span role="alert"> Plaatsen mislukt.</span>}</div>
      </form>
    </section>
  )
}
