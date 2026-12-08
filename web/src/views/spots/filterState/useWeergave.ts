import { useEffect, useState } from 'react'
import { leesWeergave, WEERGAVE_EVENT, type SpotWeergaveInstellingen } from './weergaveInstellingen'

export function useWeergave(): SpotWeergaveInstellingen {
  const [weergave, zetWeergave] = useState(leesWeergave)
  useEffect(() => {
    const bijwerken = () => zetWeergave(leesWeergave())
    window.addEventListener(WEERGAVE_EVENT, bijwerken)
    return () => window.removeEventListener(WEERGAVE_EVENT, bijwerken)
  }, [])
  return weergave
}
