import { useEffect } from 'react'
import { Navigate, useLocation, useRoutes } from 'react-router'
import { routes } from '@/routes'
import { useAanmelding } from '@/onderdelen/aanmelding'
import Loader from '@/components/Loader'
import { useQuery } from '@tanstack/react-query'
import { haal } from '@/api/client'
import InstallatieWizard from '@/schermen/wizard/InstallatieWizard'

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
  const installatie = useQuery({ queryKey: ['installatie-status'], queryFn: () => haal<{ nodig: boolean; accountsAan: boolean }>('/api/instellen/status'), staleTime: 30_000, retry: false })
  if (pathname.startsWith('/auth/')) return scherm
  // Server onbereikbaar: één rustig scherm. Niet terug naar de lader, anders bouwt de pagina zich eindeloos opnieuw op.
  if (!status.data && status.errorUpdateCount > 0) return <GeenServer opnieuw={() => void status.refetch()} />
  if (status.isPending) return <Loader height="100vh" />
  if (installatie.data?.nodig) return <InstallatieWizard />
  // Zijn er accounts en is niemand aangemeld, dan eerst aanmelden.
  if (status.data?.accountsAan && !status.data.aangemeld) return <Navigate to="/auth/login" replace />
  return scherm
}

export default App
