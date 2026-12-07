// De werkende schermen uit web-old, getoond binnen de SmartAdmin-indeling.
import { useLocation } from 'react-router'
import { leesRoute } from '@/onderdelen/route'
import { SpotDetail } from '@/schermen/detail/SpotDetail'
import { Instellingen } from '@/schermen/instellingen/Instellingen'
import { Plugins } from '@/schermen/plugins/Plugins'
import { NzbDetail } from '@/schermen/nzb/NzbDetail'
import { Bibliotheek } from '@/schermen/bibliotheek/Bibliotheek'
import { Downloads } from '@/schermen/downloads/Downloads'
import { StatusOverzicht } from '@/schermen/status/ServerStatus'

const OudScherm = () => {
  const { pathname, search } = useLocation()
  const route = leesRoute(`#${pathname}${search}`)
  return (
    <div className="content-wrapper">
      {/* De oude stijlen zijn donker; dit kader houdt ze leesbaar tot ze licht zijn gemaakt. */}
      <div className={['instellingen', 'plugins', 'status', 'bibliotheek'].includes(route.scherm) ? undefined : 'oud-scherm'} data-bs-theme={['instellingen', 'plugins', 'status', 'bibliotheek'].includes(route.scherm) ? undefined : 'dark'}>
      {route.scherm === 'detail' && <SpotDetail id={route.id} groep={route.groep} versies={route.versies} melding={route.melding} />}
      {/* key: een ander onderdeel uit het menu bouwt het scherm opnieuw op */}
      {route.scherm === 'instellingen' && <Instellingen key={search} />}
      {route.scherm === 'plugins' && <Plugins id={route.id} />}
      {route.scherm === 'nzb' && <NzbDetail id={route.id} />}
      {route.scherm === 'bibliotheek' && <Bibliotheek />}
      {route.scherm === 'downloads' && <Downloads />}
      {route.scherm === 'status' && <StatusOverzicht />}
      </div>
    </div>
  )
}

export default OudScherm
