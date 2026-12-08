import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, ApiFout } from '../api/client'
import type { BibliotheekItem } from '../api/typen'
import styles from './BibliotheekKnop.module.css'

export function BibliotheekKnop({ nzbId: beginId, spotId }: { nzbId?: string; spotId?: string }) {
  const cache = useQueryClient()
  const [nzbId, setNzbId] = useState(beginId ?? '')
  const [toegevoegd, setToegevoegd] = useState(false)
  const [hintGesloten, zetHintGesloten] = useState(false)
  const lijst = useQuery({ queryKey: ['bibliotheek'], queryFn: api.bibliotheek, retry: false })
  const bestaat = toegevoegd || Boolean(nzbId && lijst.data?.some(item => item.nzbId === nzbId))
  const toevoegen = useMutation({
    mutationFn: async () => {
      const id = nzbId || (spotId ? (await api.spotNzb(spotId)).id : '')
      if (!id) throw new Error('Er is geen NZB beschikbaar om toe te voegen.')
      const item = await api.bibliotheekToevoegen(id)
      return { id, item }
    },
    onSuccess: ({ id, item }) => {
      setNzbId(id); setToegevoegd(true)
      cache.setQueryData<BibliotheekItem[]>(['bibliotheek'], current => [item, ...(current ?? []).filter(entry => entry.nzbId !== id)])
    },
  })
  const verwijderen = useMutation({
    mutationFn: () => api.bibliotheekVerwijderen(nzbId),
    onSuccess: () => { setToegevoegd(false); void cache.invalidateQueries({ queryKey: ['bibliotheek'] }) },
  })
  const error = toevoegen.error ?? verwijderen.error
  const nietIngesteld = error instanceof ApiFout && error.status === 409

  return <div className={styles.rij}>
    <button type="button" onClick={() => { zetHintGesloten(false); toevoegen.mutate() }} disabled={toevoegen.isPending || bestaat}>
      {toevoegen.isPending ? 'Toevoegen…' : bestaat ? 'In bibliotheek ✓' : 'In bibliotheek'}
    </button>
    {bestaat && <button type="button" onClick={() => verwijderen.mutate()} disabled={verwijderen.isPending}>{verwijderen.isPending ? 'Verwijderen…' : 'Verwijderen'}</button>}
    {nietIngesteld && !hintGesloten && <div className={styles.hint} role="dialog" aria-label="Bibliotheek instellen">
      <button type="button" className={styles.sluiten} aria-label="Bibliotheekhint sluiten" onClick={() => zetHintGesloten(true)}>×</button>
      <p>{error.message}</p><a href="#/instellingen?tab=bibliotheek">Naar Instellingen → Bibliotheek</a>
    </div>}
    {error && !nietIngesteld && <p role="alert">{error.message}</p>}
  </div>
}
