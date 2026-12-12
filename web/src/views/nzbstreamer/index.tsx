import { useQuery } from '@tanstack/react-query'
import { Navigate } from 'react-router'
import { Spinner } from 'react-bootstrap'
import PageMeta from '@/components/PageMeta'

const Page = () => {
  const plugin = useQuery({
    queryKey: ['plugin-beschikbaar', 'spottoevoegen'],
    queryFn: async () => (await fetch('/api/plugin/spottoevoegen/beschikbaar')).ok,
    staleTime: 30_000,
    retry: false,
  })

  if (plugin.isPending) return <div className="content-wrapper"><Spinner animation="border" role="status" /></div>
  if (plugin.data !== true) return <Navigate to="/404" replace />
  return (
    <div className="content-wrapper d-flex flex-column" style={{ minHeight: '80vh' }}>
      <PageMeta title="Spot toevoegen" />
      <iframe title="Spot toevoegen" src="/api/plugin/spottoevoegen/" className="flex-grow-1 border-0" />
    </div>
  )
}

export default Page
