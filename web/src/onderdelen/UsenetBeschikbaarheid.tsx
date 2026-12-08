import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { api } from '../api/client'
import type { Beschikbaarheid } from '../api/typen'
import styles from './UsenetBeschikbaarheid.module.css'
import { leesNzbVanSpot, zetNzbVanSpot } from './nzbVanSpot'
import { leesWeergave, WEERGAVE_EVENT } from '@/views/spots/filterState/weergaveInstellingen'

export function UsenetBeschikbaarheid({ nzbId: beginId, spotId }: { nzbId?: string; spotId?: string }) {
  const cache = useQueryClient()
  const [zichtbaar, zetZichtbaar] = useState(() => leesWeergave().toonBeschikbaarheid === true)
  useEffect(() => {
    const bijwerken = () => zetZichtbaar(leesWeergave().toonBeschikbaarheid === true)
    window.addEventListener(WEERGAVE_EVENT, bijwerken)
    return () => window.removeEventListener(WEERGAVE_EVENT, bijwerken)
  }, [])
  const [nzbId, setNzbId] = useState(() => beginId ?? (spotId ? leesNzbVanSpot(spotId) : ''))
  const query = useQuery({ queryKey: ['beschikbaarheid', nzbId], queryFn: () => api.beschikbaarheid(nzbId), enabled: zichtbaar && Boolean(nzbId), retry: false })
  const controleren = useMutation({
    mutationFn: async () => {
      const id = nzbId || (spotId ? (await api.spotNzb(spotId)).id : '')
      if (!id) throw new Error('Er is geen NZB beschikbaar om te controleren.')
      const uitslag = await api.beschikbaarheidControleren(id)
      return { id, uitslag }
    },
    onSuccess: ({ id, uitslag }: { id: string; uitslag: Beschikbaarheid }) => {
      setNzbId(id)
      cache.setQueryData(['beschikbaarheid', id], uitslag)
      if (spotId) {
        zetNzbVanSpot(spotId, id)
        cache.setQueryData(['nzb-van-spot', spotId], id)
      }
      void cache.invalidateQueries({ queryKey: ['beschikbaarheid-lijst'] })
    },
  })
  // Nog nooit gecontroleerd: bij het openen van de pagina meteen doen (één keer; daarna met de knop).
  const gedaan = useRef(false)
  const nooit = zichtbaar && (!nzbId || (query.isSuccess && !query.data))
  const start = controleren.mutate
  useEffect(() => {
    if (!nooit || gedaan.current) return
    // Uitgesteld, zodat een direct weer gesloten pagina (en StrictMode) niets start.
    const wacht = window.setTimeout(() => { gedaan.current = true; start() }, 300)
    return () => window.clearTimeout(wacht)
  }, [nooit, start])
  if (!zichtbaar) return null
  const kandidaat = controleren.data?.uitslag ?? query.data
  const uitslag = kandidaat && typeof kandidaat.compleet === 'boolean' && Number.isFinite(kandidaat.percentage) ? kandidaat : null
  const melding = controleren.error instanceof Error ? controleren.error.message : query.error instanceof Error ? query.error.message : ''
  const alternatief = uitslag && !uitslag.compleet ? uitslag.alternatief : null

  return <section className={styles.blok} aria-label="Usenet-beschikbaarheid">
    {uitslag?.compleet
      ? <span className={`${styles.chip} ${styles.compleet}`} role="status">Compleet · 100%</span>
      : uitslag
        ? <span className={`${styles.chip} ${styles.gaten}`} role="status">{uitslag.percentage.toLocaleString('nl-NL', { maximumFractionDigits: 1 })}% aanwezig</span>
        : <span className={styles.chip} role="status">Nooit gecontroleerd</span>}
    <button type="button" onClick={() => controleren.mutate()} disabled={controleren.isPending}>
      {controleren.isPending ? (nzbId ? 'Controleren…' : 'NZB ophalen en controleren…') : 'Nu controleren'}
    </button>
    {melding && <p role="alert">{melding}</p>}
    {uitslag && !uitslag.compleet && <>
      <p className={styles.waarschuwing}>Er ontbreken stukken (PAR2 kan een deel herstellen)</p>
      {alternatief && <button type="button" className={styles.alternatief} onClick={() => { window.location.hash = `/detail/${encodeURIComponent(alternatief.messageId)}` }}>
        Neem {alternatief.titel}
      </button>}
    </>}
  </section>
}
