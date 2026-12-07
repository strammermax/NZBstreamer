import { Navigate, useLocation, useRoutes } from 'react-router'
import { routes } from '@/routes'
import { useAanmelding } from '@/onderdelen/aanmelding'
import Loader from '@/components/Loader'

const App = () => {
  const scherm = useRoutes(routes)
  const { pathname } = useLocation()
  const status = useAanmelding()
  if (pathname.startsWith('/auth/')) return scherm
  if (status.isPending) return <Loader height="100vh" />
  // Zijn er accounts en is niemand aangemeld, dan eerst aanmelden.
  if (status.data?.accountsAan && !status.data.aangemeld) return <Navigate to="/auth/login" replace />
  return scherm
}

export default App
