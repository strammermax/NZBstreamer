import AppLogo from '@/components/AppLogo'
import NotificationDropdown from '@/layouts/components/topbar/components/NotificationDropdown'
import ProfileDropdown from '@/layouts/components/topbar/components/ProfileDropdown'
import VirtualAssistant from '@/layouts/components/topbar/components/VirtualAssistant'
import { useLayoutContext } from '@/context/useLayoutContext'
import ToggleMobileMenu from '@/layouts/components/topbar/components/ToggleMobileMenu'
import ToggleSidenav from '@/layouts/components/topbar/components/ToggleSidenav'
import ThemeToggler from '@/layouts/components/topbar/components/ThemeToggler.tsx'
import MaximizeScreen from '@/layouts/components/topbar/components/MaximizeScreen.tsx'
import { basePath } from '@/helpers'
import ZoekSpots from '@/layouts/components/topbar/components/ZoekSpots'
import HaalNieuweSpots from '@/layouts/components/topbar/components/HaalNieuweSpots'
import LiveVerkeer from '@/onderdelen/LiveVerkeer'

const Topbar = () => {
  const { customizer } = useLayoutContext()
  return (
    <header className="app-header">
      <div className="d-flex flex-grow-1 w-100 me-auto align-items-center">
        <AppLogo />

        <ToggleMobileMenu />

        <ToggleSidenav />

        <ZoekSpots />
      </div>

      <div className="d-none d-lg-block"><LiveVerkeer compact /></div>
      <button type="button" className="btn btn-system hidden-mobile" onClick={customizer.toggle} aria-label="Open Settings">
        <svg className="sa-icon sa-icon-2x">
          <use href={`${basePath}/icons/sprite.svg#settings`}></use>
        </svg>
      </button>

      <ThemeToggler />

      <VirtualAssistant />

      <MaximizeScreen />

      <HaalNieuweSpots />

      <NotificationDropdown />

      <ProfileDropdown />
    </header>
  )
}

export default Topbar
