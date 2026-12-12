import { useEffect, useState } from 'react'
import { Navigate, useLocation, useRoutes } from 'react-router'
import { routes } from '@/routes'
import { useAanmelding } from '@/onderdelen/aanmelding'
import Loader from '@/components/Loader'
import { useQuery } from '@tanstack/react-query'
import { haal } from '@/api/client'
import InstallatieWizard from '@/views/setup/InstallatieWizard'
import type { ServerUpdateStatus } from '@/api/typen'

const ServerUpdateWaarschuwing = () => {
  const [update, zetUpdate] = useState<ServerUpdateStatus | null>(null)
  useEffect(() => {
    const stroom = new EventSource('/api/meldingen/stroom')
    const waarschuwing = (event: Event) => {
      try { zetUpdate(JSON.parse((event as MessageEvent<string>).data) as ServerUpdateStatus) } catch { /* Onverwachte eventinhoud negeren. */ }
    }
    stroom.addEventListener('server-update', waarschuwing)
    return () => stroom.close()
  }, [])
  if (!update) return null
  return <div className="alert alert-warning position-fixed top-0 start-50 translate-middle-x mt-3 shadow" role="alert" aria-live="assertive" style={{ zIndex: 1100, width: 'min(46rem, calc(100vw - 2rem))' }}>
    <div className="d-flex justify-content-between align-items-start gap-3"><span><strong>Serverherstart aangekondigd.</strong> NZBstreamer werkt bij naar versie {update.nieuwsteVersie ?? 'de nieuwste versie'} en start zo opnieuw.</span><button type="button" className="btn-close" aria-label="Melding sluiten" onClick={() => zetUpdate(null)} /></div>
  </div>
}

const GeenServer = ({ opnieuw }: { opnieuw: () => void }) => {
  useEffect(() => {
    const timer = window.setInterval(opnieuw, 3000)
    return () => window.clearInterval(timer)
  }, [opnieuw])
  return (
    <div className="d-flex flex-column align-items-center justify-content-center text-center p-3" style={{ minHeight: '100vh' }} role="status">
      <h1 className="h4">De server is niet bereikbaar</h1>
      <p className="text-muted mb-0">NZBstreamer probeert het elke paar seconden opnieuw. De pagina komt vanzelf terug.</p>
    </div>
  )
}

const App = () => {
  const scherm = useRoutes(routes)
  const { pathname } = useLocation()
  const status = useAanmelding()
  const installatie = useQuery({ queryKey: ['installatie-status'], queryFn: () => haal<{ nodig: boolean; accountsAan: boolean; accountsVereist?: boolean }>('/api/instellen/status'), staleTime: 30_000, retry: false })
  if (pathname.startsWith('/auth/')) return scherm
  // De eerste inrichting is bereikbaar voordat de server externe aanmeldstatus toestaat.
  if (installatie.data?.nodig && !installatie.data.accountsAan) return <InstallatieWizard accountsVereist={installatie.data.accountsVereist} beheerderNodig={installatie.data.accountsVereist} />
  // Server onbereikbaar: één rustig scherm. Niet terug naar de lader, anders bouwt de pagina zich eindeloos opnieuw op.
  if (!status.data && status.errorUpdateCount > 0) return <GeenServer opnieuw={() => void status.refetch()} />
  if (status.isPending) return <Loader height="100vh" />
  // Zijn er accounts en is niemand aangemeld, dan eerst aanmelden.
  if (status.data?.accountsAan && !status.data.aangemeld) return <Navigate to="/auth/login" replace />
  if (installatie.data?.nodig) return <InstallatieWizard accountsVereist={installatie.data.accountsVereist} />
  return <>{scherm}<ServerUpdateWaarschuwing /></>
}

export default App
