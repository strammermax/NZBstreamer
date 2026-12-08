import { useLocation } from 'react-router'
import PageBreadcrumb from '@/components/PageBreadcrumb.tsx'

// Tijdelijke pagina tot het echte scherm uit web-old is overgezet.
const Page = () => {
  const { pathname, search } = useLocation()
  return (
    <div className="content-wrapper">
      <PageBreadcrumb title={'NZBstreamer'} subTitle1={'In aanbouw'} />
      <p className="text-muted">
        Dit scherm ({pathname + search}) wordt nog overgezet.
      </p>
    </div>
  )
}

export default Page
