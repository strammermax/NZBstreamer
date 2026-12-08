// Bladeren door een EPUB of CBZ, hoofdstuk voor hoofdstuk.
import { useEffect, useState } from 'react'
import { Alert, Button } from 'react-bootstrap'
import type { Boek } from './epub'

const BoekLezer = ({ boek, titel }: { boek: Boek; titel: string }) => {
  const sleutel = `nzbstreamer.boek.${titel}`
  const [nr, setNr] = useState(() => Math.min(boek.aantal - 1, Number(localStorage.getItem(sleutel)) || 0))
  const [html, setHtml] = useState('')
  const [fout, setFout] = useState('')

  // De plek wordt onthouden, zodat je later verder leest.
  useEffect(() => {
    let weg = false
    localStorage.setItem(sleutel, String(nr))
    setFout('')
    boek.hoofdstuk(nr).then((h) => { if (!weg) setHtml(h) }).catch((e: Error) => { if (!weg) setFout(e.message) })
    return () => { weg = true }
  }, [boek, nr, sleutel])

  return (
    <div className="d-flex flex-column h-100">
      <div className="d-flex justify-content-center align-items-center gap-3 py-2 border-bottom">
        <Button size="sm" variant="outline-primary" disabled={nr === 0} onClick={() => setNr(nr - 1)}>← Vorige</Button>
        <span>{nr + 1} van {boek.aantal}</span>
        <Button size="sm" variant="outline-primary" disabled={nr === boek.aantal - 1} onClick={() => setNr(nr + 1)}>Volgende →</Button>
      </div>
      {fout ? <Alert variant="danger" className="m-3">{fout}</Alert> : <iframe key={nr} sandbox="" srcDoc={html} title={titel} className="flex-grow-1 w-100 border-0 bg-white" />}
    </div>
  )
}

export default BoekLezer
