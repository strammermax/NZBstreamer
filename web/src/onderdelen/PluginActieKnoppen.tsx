import { useState } from 'react'
import { Button } from 'react-bootstrap'
import { usePluginActies, voerActieUit } from './pluginActies'

type Props = { messageId?: string; nzbId?: string; categorie?: number; className?: string; variant?: string; verborgen?: string[] }

// Met een nzbId horen de acties bij een NZB, anders bij een spot.
const PluginActieKnoppen = ({ messageId, nzbId, categorie, className = '', variant = 'primary', verborgen = [] }: Props) => {
  const acties = usePluginActies(nzbId ? 'nzb' : 'spot', categorie)
  const [bezig, setBezig] = useState('')
  return acties.filter((a) => !verborgen.includes(`${a.plugin}/${a.id}`)).map((a) => {
    const sleutel = `${a.plugin}/${a.id}`
    return (
      <Button key={sleutel} size="sm" variant={variant} className={`${className} text-nowrap`} disabled={bezig === sleutel}
        onClick={() => { setBezig(sleutel); void voerActieUit(a, nzbId ? { nzbId } : { messageId }).finally(() => setBezig('')) }}>
        {a.icoon && <><svg className="sa-icon kaart-icoon d-inline-block align-text-bottom" aria-hidden="true"><use href={`/icons/sprite.svg#${a.icoon}`}></use></svg>{' '}</>}
        {a.label}
      </Button>
    )
  })
}

export default PluginActieKnoppen
