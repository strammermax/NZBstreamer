import { useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { Link } from 'react-router'
import PageMeta from '@/components/PageMeta.tsx'
import { aanmelden, naarStart, useAanmelding } from '@/onderdelen/aanmelding'
import AanmeldKaart, { Veld } from '../AanmeldKaart'

const Login = () => {
  const [naam, setNaam] = useState('')
  const [wachtwoord, setWachtwoord] = useState('')
  const status = useAanmelding()
  const actie = useMutation({ mutationFn: () => aanmelden(naam.trim(), wachtwoord), onSuccess: () => naarStart() })

  return (
    <>
      <PageMeta title="Aanmelden" />
      <AanmeldKaart titel="Aanmelden" uitleg="Meld je aan bij NZBstreamer" knop="Aanmelden" bezig={actie.isPending} fout={actie.error?.message ?? ''} verstuur={() => actie.mutate()}>
        <Veld id="naam" label="Naam" autoComplete="username" required value={naam} onChange={setNaam} />
        <Veld id="wachtwoord" label="Wachtwoord" type="password" autoComplete="current-password" required value={wachtwoord} onChange={setWachtwoord} />
        {status.data?.accountsAan === false && <p>Er is nog geen account. <Link to="/auth/register" className="text-white text-decoration-underline">Maak het eerste account</Link></p>}
      </AanmeldKaart>
    </>
  )
}

export default Login
