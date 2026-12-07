import type { ReactNode } from 'react'
import AppLogo from '../../components/AppLogo'
import MaximizeScreen from './MaximizeScreen'
import ThemeToggler from './ThemeToggler'
import ToggleSidenav from './ToggleSidenav'

/** `menuKnop` = knop voor smalle schermen, `children` = de knoppen rechts. */
const Topbar = ({ titel, menuKnop, children }: { titel?: string; menuKnop?: ReactNode; children?: ReactNode }) => (
  <header className="app-header">
    <div className="d-flex flex-grow-1 w-100 me-auto align-items-center">
      <AppLogo />
      {menuKnop}
      <ToggleSidenav />
      <h1 className="h6 mb-0 text-muted d-none d-md-block">{titel}</h1>
    </div>
    {children}
    <ThemeToggler />
    <MaximizeScreen />
  </header>
)

export default Topbar
