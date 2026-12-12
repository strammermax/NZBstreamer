import { Dropdown, DropdownDivider, DropdownItem, DropdownMenu, DropdownToggle } from 'react-bootstrap'
import { Link } from 'react-router'
import { afmelden, naarStart, useAanmelding } from '@/onderdelen/aanmelding'

const ProfileDropdown = () => {
  const status = useAanmelding().data
  const naam = status?.naam ?? 'Geen account'
  const letter = <span className="profile-image profile-image-md rounded-circle d-inline-flex align-items-center justify-content-center bg-primary text-white fw-bold">{(status?.naam ?? '?')[0].toUpperCase()}</span>

  return (
    <Dropdown>
      <DropdownToggle as={'a'} type="button" title={naam} className="btn-system bg-transparent d-flex flex-shrink-0 align-items-center justify-content-center no-arrow" aria-label="Accountmenu openen">
        {letter}
      </DropdownToggle>

      <DropdownMenu className="dropdown-menu-animated dropdown-menu-end">
        <div className="notification-header rounded-top mb-2">
          <div className="d-flex flex-row align-items-center gap-2 mt-1 mb-1 color-white">
            {letter}
            <div className="info-card-text">
              <div className="fs-lg text-truncate text-truncate-lg">{naam}</div>
              <span className="text-truncate text-truncate-md opacity-80 fs-sm">{status?.rol ?? 'iedereen kan alles'}</span>
            </div>
          </div>
        </div>
        <DropdownItem as={Link} to="/instellingen">
          <span>Instellingen</span>
        </DropdownItem>
        {status?.accountsAan && status.aangemeld && <DropdownItem as={Link} to="/mijn-voorkeuren"><span>Mijn pluginvoorkeuren</span></DropdownItem>}
        {status?.aangemeld && <DropdownItem as={Link} to="/gebruikers"><span>Mijn wachtwoord</span></DropdownItem>}
        <DropdownDivider className="m-0"></DropdownDivider>
        {status?.aangemeld
          ? <DropdownItem className="py-3 fw-500 text-danger" onClick={() => void afmelden().then(() => naarStart('/auth/login'))}>Afmelden</DropdownItem>
          : <DropdownItem className="py-3 fw-500" as={Link} to="/auth/register">Eerste account maken</DropdownItem>}
      </DropdownMenu>
    </Dropdown>
  )
}

export default ProfileDropdown
