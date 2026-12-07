// Alleen voor het eerste account (de beheerder). Daarna maakt de beheerder de andere gebruikers aan.
import { useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { Link } from 'react-router'
import PageMeta from '@/components/PageMeta.tsx'
import { aanmelden, eersteAccount, naarStart, useAanmelding } from '@/onderdelen/aanmelding'
import AanmeldKaart, { Veld } from '../AanmeldKaart'

const Register = () => {
  const [naam, setNaam] = useState('')
  const [wachtwoord, setWachtwoord] = useState('')
  const [herhaal, setHerhaal] = useState('')
  const [code, setCode] = useState('')
  const status = useAanmelding()
  const actie = useMutation({
    mutationFn: async () => {
      if (wachtwoord.length < 10) throw new Error('Het wachtwoord moet minstens 10 tekens hebben.')
      if (wachtwoord !== herhaal) throw new Error('De twee wachtwoorden zijn niet gelijk.')
      await eersteAccount(naam.trim(), wachtwoord, code.trim() || undefined)
      await aanmelden(naam.trim(), wachtwoord)
    },
    onSuccess: () => naarStart(),
  })

  if (status.data?.accountsAan && !actie.isPending) {
    return <p className="text-center text-white">Er is al een account. <Link to="/auth/login" className="text-white text-decoration-underline">Meld je aan</Link>; nieuwe gebruikers maakt de beheerder.</p>
  }
  return (
    <>
      <PageMeta title="Eerste account" />
      <AanmeldKaart titel="Eerste account" uitleg="Dit wordt de beheerder. Daarna moet iedereen zich aanmelden." knop="Account maken" bezig={actie.isPending} fout={actie.error?.message ?? ''} verstuur={() => actie.mutate()}>
        <Veld id="naam" label="Naam" autoComplete="username" required value={naam} onChange={setNaam} />
        <Veld id="wachtwoord" label="Wachtwoord" uitleg="Minstens 10 tekens" type="password" autoComplete="new-password" required value={wachtwoord} onChange={setWachtwoord} />
        <Veld id="herhaal" label="Wachtwoord nog eens" type="password" autoComplete="new-password" required value={herhaal} onChange={setHerhaal} />
        <Veld id="code" label="Instelcode" uitleg="Alleen nodig vanaf een andere computer; staat op de server in data/gebruikers-instelcode.txt" autoComplete="off" value={code} onChange={setCode} />
      </AanmeldKaart>
    </>
  )
}

export default Register
