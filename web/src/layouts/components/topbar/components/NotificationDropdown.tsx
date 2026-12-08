// Het belletje: nog geen echte meldingen (die komen met opdracht 051), dus lege tabbladen.
import { Dropdown, DropdownMenu, DropdownToggle, Tab, Tabs } from 'react-bootstrap'
import { basePath } from '@/helpers'

const TABS = [
  { id: 'meldingen', naam: 'Meldingen', icoon: 'coffee', leeg: 'Geen nieuwe meldingen' },
  { id: 'server', naam: 'Server', icoon: 'smile', leeg: 'Niets te melden over de server' },
  { id: 'agenda', naam: 'Agenda', icoon: 'calendar', leeg: 'Niets gepland' },
]

const NotificationDropdown = () => (
  <Dropdown>
    <DropdownToggle as="a" type="button" className="btn btn-system no-arrow" aria-label="Meldingen">
      <svg className="sa-icon sa-icon-2x"><use href={`${basePath}/icons/sprite.svg#bell`}></use></svg>
    </DropdownToggle>
    <DropdownMenu className="dropdown-menu-animated dropdown-xl dropdown-menu-end p-0">
      <div className="notification-header rounded-top mb-2">
        <h4 className="m-0">Meldingen</h4>
      </div>
      <Tabs defaultActiveKey="meldingen" className="nav-tabs-clean">
        {TABS.map((t) => (
          <Tab key={t.id} eventKey={t.id} title={t.naam}>
            <div className="d-flex flex-column align-items-center gap-2 text-muted py-5">
              <svg className="sa-icon sa-icon-5x sa-icon-primary" aria-hidden="true"><use href={`${basePath}/icons/sprite.svg#${t.icoon}`}></use></svg>
              <span>{t.leeg}</span>
            </div>
          </Tab>
        ))}
      </Tabs>
    </DropdownMenu>
  </Dropdown>
)

export default NotificationDropdown
