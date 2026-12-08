import { useEffect, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { FormControl } from 'react-bootstrap'

// Zoekt binnen de gekozen categorie; Enter start het zoeken.
const ZoekSpots = () => {
  const [adres] = useSearchParams()
  const navigeer = useNavigate()
  const [tekst, setTekst] = useState(adres.get('q') ?? '')
  useEffect(() => setTekst(adres.get('q') ?? ''), [adres])

  return (
    <form
      className="app-search"
      role="search"
      autoComplete="off"
      onSubmit={(e) => {
        e.preventDefault()
        const params = new URLSearchParams()
        const categorie = adres.get('categorie')
        if (categorie) params.set('categorie', categorie)
        if (tekst.trim()) params.set('q', tekst.trim())
        void navigeer({ pathname: '/', search: params.toString() })
      }}>
      <FormControl type="search" aria-label="Zoeken in spots" placeholder="Zoeken in spots…" value={tekst} onChange={(e) => setTekst(e.target.value)} />
    </form>
  )
}

export default ZoekSpots
