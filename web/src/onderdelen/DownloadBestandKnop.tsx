// ⬇ voor één bestand uit een release; pakt zo nodig eerst uit.
import { useState } from 'react'
import { Button } from 'react-bootstrap'
import { waarschuw } from '@/views/spots/waarschuw'
import { bestandAdres, bewaarAls } from './uitpakken'

const DownloadBestandKnop = ({ nzbId, naam, label }: { nzbId: string; naam: string; label: string }) => {
  const [stap, setStap] = useState('')
  const haal = async () => {
    setStap('…')
    try {
      bewaarAls(await bestandAdres(nzbId, naam, setStap), naam)
    } catch (e) {
      waarschuw(label, (e as Error).message)
    } finally {
      setStap('')
    }
  }
  return <Button size="sm" variant="outline-secondary" className="text-nowrap" disabled={stap !== ''} aria-label={`${label} downloaden`} title="Dit bestand downloaden" onClick={() => void haal()}>{stap || '⬇'}</Button>
}

export default DownloadBestandKnop
