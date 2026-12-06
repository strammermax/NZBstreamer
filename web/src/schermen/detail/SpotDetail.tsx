import { useState } from 'react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { api } from '../../api/client'
import { grootte } from '../../onderdelen/opmaak'
import styles from './Detail.module.css'

const datum = (iso: string) => new Date(iso).toLocaleString('nl-NL', { dateStyle: 'medium', timeStyle: 'short' })
const subCategorie = (code: string) => ({ z0: 'Film', z1: 'Serie', z2: 'Boek', z3: 'Erotiek' })[code] ?? code
type Actie = 'afspelen' | 'nzb'

export function SpotDetail({ id }: { id: string }) {
  const spot = useQuery({ queryKey: ['spot', id], queryFn: () => api.spot(id), retry: false })
  if (spot.isPending) return <main className={styles.pagina} role="status">Spot laden…</main>
  if (spot.isError) return <main className={styles.pagina}><button onClick={() => history.back()}>← Terug</button><p role="alert">{spot.error.message || 'De spot kon niet worden geladen.'}</p></main>
  return <SpotDetailInhoud key={id} id={id} f={spot.data} />
}

function SpotDetailInhoud({ id, f }: { id: string; f: import('../../api/typen').SpotVolledig }) {
  const [externeAfbeelding, zetExterneAfbeelding] = useState(false)
  const [afbeeldingFout, zetAfbeeldingFout] = useState(false)
  const nzb = useMutation({
    mutationFn: () => api.spotNzb(id),
    onSuccess: (data, actie: Actie) => { window.location.hash = `/${actie === 'afspelen' ? 'afspelen' : 'nzb'}/${encodeURIComponent(data.id)}` },
  })
  const intern = f.afbeelding.length > 0
  const afbeeldingSrc = intern ? api.spotAfbeeldingUrl(id, 400) : externeAfbeelding ? f.afbeeldingUrl : null
  const afbeeldingLink = intern ? api.spotAfbeeldingUrl(id) : f.afbeeldingUrl
  const website = (() => {
    if (!f.website) return null
    try { const url = new URL(f.website); return url.protocol === 'http:' || url.protocol === 'https:' ? url.href : null } catch { return null }
  })()
  const labels = f.subCats.map(subCategorie)

  return <main className={styles.pagina}>
    <header className={styles.kop}>
      <button onClick={() => history.back()}>← Terug</button>
      <span className={styles.label}>{f.tag}</span>
      {f.geverifieerd && <span className={`${styles.label} ${styles.ok}`}>✓ Geverifieerd</span>}
      <h2>{f.titel}</h2>
    </header>
    <section className={styles.spotMeta} aria-label="Spotgegevens">
      <span>👤 {f.poster}</span>
      {f.spotterId && <small>Spotter-id: {f.spotterId}</small>}
      <span>📅 {datum(f.datum)}</span>
      <span>📦 {grootte(f.grootte)}</span>
      {labels.map((label, index) => <span className={styles.label} key={`${f.subCats[index]}-${index}`}>{label}</span>)}
      {website && <a href={website} target="_blank" rel="noopener noreferrer">Website ↗</a>}
    </section>
    <div className={styles.spotInhoud}>
      <section className={styles.spotAfbeelding} aria-label="Spotafbeelding">
        {afbeeldingSrc && !afbeeldingFout && <a href={afbeeldingLink ?? undefined} target="_blank" rel="noopener noreferrer" title="Originele afbeelding openen">
          <img src={afbeeldingSrc} alt={`Afbeelding: ${f.titel}`} loading="lazy" width={f.afbeeldingBreedte ?? undefined} height={f.afbeeldingHoogte ?? undefined} onError={() => zetAfbeeldingFout(true)} />
        </a>}
        {(!afbeeldingSrc || afbeeldingFout) && <div className={styles.spotPlaatshouder} role="img" aria-label="Geen afbeelding beschikbaar">{f.titel.trim().charAt(0).toUpperCase() || '—'}</div>}
        {!intern && f.afbeeldingUrl && !externeAfbeelding && <button onClick={() => { zetAfbeeldingFout(false); zetExterneAfbeelding(true) }}>Externe afbeelding tonen</button>}
      </section>
      <section className={styles.spotBeschrijving}>
        <h3>Beschrijving</h3>
        <p>{f.beschrijving || 'Geen beschrijving.'}</p>
        {nzb.isError && <p role="alert">{nzb.error.message || 'De NZB kon niet worden opgehaald.'}</p>}
        <div className={styles.spotActies}>
          <button className={styles.afspelen} onClick={() => nzb.mutate('afspelen')} disabled={!f.nzb.length || nzb.isPending}>{nzb.isPending ? 'NZB ophalen…' : '▶ Afspelen'}</button>
          <button onClick={() => nzb.mutate('nzb')} disabled={!f.nzb.length || nzb.isPending}>📄 NZB-bestanden</button>
        </div>
      </section>
    </div>
  </main>
}
