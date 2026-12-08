// Het belletje: de laatste meldingen. Kent de server ze nog niet, dan blijft het leeg.
import { Dropdown, DropdownMenu, DropdownToggle, Tab, Tabs } from 'react-bootstrap'
import { Link } from 'react-router'
import { basePath } from '@/helpers'
import { ERNST, useMeldingActies, useMeldingen, type Melding } from '@/onderdelen/meldingen'

const Leeg = ({ icoon, tekst }: { icoon: string; tekst: string }) => (
  <div className="d-flex flex-column align-items-center gap-2 text-muted py-5">
    <svg className="sa-icon sa-icon-5x sa-icon-primary" aria-hidden="true"><use href={`${basePath}/icons/sprite.svg#${icoon}`}></use></svg>
    <span>{tekst}</span>
  </div>
)

const Lijst = ({ meldingen, leeg, gelezen }: { meldingen: Melding[]; leeg: string; gelezen: (id: number) => void }) => {
  if (!meldingen.length) return <Leeg icoon="coffee" tekst={leeg} />
  return (
    <div className="list-group list-group-flush" style={{ maxHeight: '22rem', overflowY: 'auto' }}>
      {meldingen.map((m) => (
        <Dropdown.Item key={m.id} as={Link} to={m.link ?? '/meldingen'} className="list-group-item text-wrap" onClick={() => { if (!m.gelezen) gelezen(m.id) }}>
          <span className={`d-block ${m.gelezen ? '' : 'fw-bold'}`}><span className={`badge bg-${ERNST[m.ernst] ?? 'secondary'} me-2`}>&nbsp;</span>{m.titel}</span>
          <span className="d-block small">{m.tekst}</span>
          <span className="d-block small text-muted">{new Date(m.tijd).toLocaleString('nl-NL', { dateStyle: 'short', timeStyle: 'short' })}</span>
        </Dropdown.Item>
      ))}
    </div>
  )
}

const NotificationDropdown = () => {
  const q = useMeldingen('pagina=1&perPagina=20')
  const { markeer } = useMeldingActies()
  const alle = q.data?.meldingen ?? []
  const beheer = (m: Melding) => m.soort === 'server' || m.soort === 'update'
  const ongelezen = q.data?.ongelezen ?? 0
  const gelezen = (id: number) => void markeer([id]).catch(() => {})
  return (
    <Dropdown>
      <DropdownToggle as="a" type="button" className="btn btn-system no-arrow" aria-label={ongelezen ? `Meldingen, ${ongelezen} ongelezen` : 'Meldingen'}>
        {ongelezen > 0 && <span className="badge badge-icon pos-top pos-end">{ongelezen > 99 ? '99+' : ongelezen}</span>}
        <svg className="sa-icon sa-icon-2x"><use href={`${basePath}/icons/sprite.svg#bell`}></use></svg>
      </DropdownToggle>
      <DropdownMenu className="dropdown-menu-animated dropdown-xl dropdown-menu-end p-0">
        <div className="notification-header rounded-top mb-2">
          <h4 className="m-0">Meldingen</h4>
        </div>
        <Tabs defaultActiveKey="meldingen" className="nav-tabs-clean">
          <Tab eventKey="meldingen" title="Meldingen"><Lijst meldingen={alle.filter((m) => !beheer(m))} leeg="Geen nieuwe meldingen" gelezen={gelezen} /></Tab>
          <Tab eventKey="server" title="Server"><Lijst meldingen={alle.filter(beheer)} leeg="Niets te melden over de server" gelezen={gelezen} /></Tab>
          <Tab eventKey="agenda" title="Agenda"><Leeg icoon="calendar" tekst="Niets gepland" /></Tab>
        </Tabs>
        <div className="py-2 px-3 text-end border-top"><Dropdown.Item as={Link} to="/meldingen" className="d-inline w-auto small">Alle meldingen</Dropdown.Item></div>
      </DropdownMenu>
    </Dropdown>
  )
}

export default NotificationDropdown
