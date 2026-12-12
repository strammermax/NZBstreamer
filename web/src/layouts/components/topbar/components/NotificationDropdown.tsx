// Het belletje: de laatste meldingen. Kent de server ze nog niet, dan blijft het leeg.
import { useEffect, useRef, useState } from 'react'
import { Dropdown, DropdownMenu, DropdownToggle, Form, Tab, Tabs } from 'react-bootstrap'
import { Link } from 'react-router'
import { basePath } from '@/helpers'
import { ERNST, useMeldingActies, useMeldingen, type Melding } from '@/onderdelen/meldingen'
import { useRecenteSpots } from '@/onderdelen/recenteSpots'
import { browserMeldingMogelijk, leesBrowserMeldingInstellingen, nieuweSpotIds, vraagBrowserMeldingToestemming, schrijfBrowserMeldingInstellingen, toonBrowserMelding } from '@/onderdelen/browserMeldingen'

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
        <Dropdown.Item key={m.id} as={Link} to={m.link ?? '/meldingen'} className="list-group-item text-wrap d-flex align-items-start gap-2" onClick={() => { if (!m.gelezen) gelezen(m.id) }}>
          {m.poster && <img src={m.poster} alt="" width={32} referrerPolicy="no-referrer" className="rounded flex-shrink-0" />}
          <span className="flex-grow-1">
            <span className={`d-block ${m.gelezen ? '' : 'fw-bold'}`}><span className={`badge bg-${ERNST[m.ernst] ?? 'secondary'} me-2`}>&nbsp;</span>{m.titel}</span>
            <span className="d-block small">{m.tekst}</span>
            <span className="d-block small text-muted">{new Date(m.tijd).toLocaleString('nl-NL', { dateStyle: 'short', timeStyle: 'short' })}</span>
          </span>
        </Dropdown.Item>
      ))}
    </div>
  )
}

const NotificationDropdown = () => {
  const q = useMeldingen('pagina=1&perPagina=20')
  const spots = useRecenteSpots()
  const [tab, zetTab] = useState('meldingen')
  const [toestemmingOntbreekt, zetToestemmingOntbreekt] = useState(false)
  const { markeer } = useMeldingActies()
  const [instellingen, setInstellingen] = useState(leesBrowserMeldingInstellingen)
  const vorigeSpots = useRef<Set<string> | null>(null)
  const vorigeMeldingen = useRef<Set<number> | null>(null)
  const alle = q.data?.meldingen ?? []
  const beheer = (m: Melding) => m.soort === 'server' || m.soort === 'update'
  const ongelezen = q.data?.ongelezen ?? 0
  const gelezen = (id: number) => void markeer([id]).catch(() => {})
  useEffect(() => {
    if (!spots.data) return
    const ids = spots.data.spots.map(s => s.messageId)
    const vorig = vorigeSpots.current
    if (vorig && instellingen.nieuweSpots) for (const id of nieuweSpotIds(ids, vorig).slice(0, 5)) {
      const spot = spots.data.spots.find(s => s.messageId === id)
      if (spot) toonBrowserMelding('Nieuwe spot', spot.titel, `/detail/${encodeURIComponent(id)}`)
    }
    vorigeSpots.current = new Set([...ids, ...(vorig ?? [])].slice(0, 100))
  }, [spots.data, instellingen.nieuweSpots])
  useEffect(() => {
    if (!q.data) return
    const vorig = vorigeMeldingen.current
    if (vorig && instellingen.wensen) for (const melding of alle) {
      if (!vorig.has(melding.id) && (melding.soort === 'wens' || melding.soort === 'wens-aflevering')) toonBrowserMelding(melding.titel, melding.tekst, melding.link)
    }
    vorigeMeldingen.current = new Set([...alle.map(m => m.id), ...(vorig ?? [])].slice(0, 100))
  }, [q.data, instellingen.wensen, alle])
  const bewaarInstelling = (sleutel: 'nieuweSpots' | 'wensen', aan: boolean) => {
    setInstellingen(huidig => {
      const nieuw = { ...huidig, [sleutel]: aan }
      schrijfBrowserMeldingInstellingen(nieuw)
      return nieuw
    })
  }
  const zetInstelling = (sleutel: 'nieuweSpots' | 'wensen', aan: boolean) => {
    if (!aan) { bewaarInstelling(sleutel, false); return }
    // Roep requestPermission direct vanuit de click-handler aan: browsers eisen een user gesture.
    void vraagBrowserMeldingToestemming().then(toegestaan => {
      if (toegestaan) bewaarInstelling(sleutel, true)
      zetToestemmingOntbreekt(!toegestaan)
    })
  }
  const meldingenMogelijk = browserMeldingMogelijk()
  const geblokkeerd = meldingenMogelijk && Notification.permission === 'denied'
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
        <div className="px-3 py-2 border-bottom" aria-label="Bureaubladmeldingen">
          <div className="small fw-bold mb-1">Bureaubladmeldingen</div>
          <Form.Check type="switch" id="browser-melding-spots" label="Nieuwe spots" checked={instellingen.nieuweSpots} disabled={!meldingenMogelijk || geblokkeerd} onChange={e => zetInstelling('nieuweSpots', e.target.checked)} />
          <Form.Check type="switch" id="browser-melding-wensen" label="Gevonden wensen" checked={instellingen.wensen} disabled={!meldingenMogelijk || geblokkeerd} onChange={e => zetInstelling('wensen', e.target.checked)} />
          {!meldingenMogelijk && <p className="small text-muted mb-0">{window.isSecureContext === false ? 'Open NZBstreamer via HTTPS om bureaubladmeldingen in te schakelen.' : 'Deze browser ondersteunt hier geen bureaubladmeldingen.'}</p>}
          {meldingenMogelijk && (geblokkeerd || toestemmingOntbreekt) && <p className="small text-muted mb-0">Geef deze site toestemming voor meldingen in je browser.</p>}
        </div>
        <Tabs activeKey={tab} onSelect={sleutel => { if (sleutel) zetTab(sleutel) }} className="nav-tabs-clean">
          <Tab eventKey="meldingen" title="Meldingen"><Lijst meldingen={alle.filter((m) => !beheer(m))} leeg="Geen nieuwe meldingen" gelezen={gelezen} /></Tab>
          <Tab eventKey="server" title="Server"><Lijst meldingen={alle.filter(beheer)} leeg="Niets te melden over de server" gelezen={gelezen} /></Tab>
          <Tab eventKey="spots" title="Spots">
            {!spots.data?.spots.length ? <Leeg icoon="radio" tekst="Geen nieuwe spots" /> : <div className="list-group list-group-flush" style={{ maxHeight: '22rem', overflowY: 'auto' }}>
              {spots.data.spots.slice(0, 10).map(spot => <Dropdown.Item as={Link} to={`/detail/${encodeURIComponent(spot.messageId)}`} key={spot.messageId} className="list-group-item text-wrap">
                <span className="d-block fw-bold">{spot.titel}</span><span className="small text-muted">{spot.tag} · {new Date(spot.datum).toLocaleString('nl-NL', { dateStyle: 'short', timeStyle: 'short' })}</span>
              </Dropdown.Item>)}
            </div>}
          </Tab>
        </Tabs>
        <div className="py-2 px-3 text-end border-top"><Dropdown.Item as={Link} to={tab === 'spots' ? '/meldingen?tab=spots' : '/meldingen'} className="d-inline w-auto small">{tab === 'spots' ? 'Recente spots bekijken' : 'Alle meldingen'}</Dropdown.Item></div>
      </DropdownMenu>
    </Dropdown>
  )
}

export default NotificationDropdown
