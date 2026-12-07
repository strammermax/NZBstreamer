import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../api/client'
import styles from '../instellingen/Instellingen.module.css'
import ComponentCard from '@/components/ComponentCard'
import { Alert, Badge, Button, Form, Table } from 'react-bootstrap'

export function Bibliotheek() {
  const cache = useQueryClient()
  const [filter, zetFilter] = useState<'alles' | 'automatisch' | 'zelf'>('alles')
  const lijst = useQuery({ queryKey: ['bibliotheek'], queryFn: api.bibliotheek, retry: false })
  const verwijderen = useMutation({ mutationFn: api.bibliotheekVerwijderen, onSuccess: () => cache.invalidateQueries({ queryKey: ['bibliotheek'] }) })
  const zichtbaar = (lijst.data ?? []).filter(item => filter === 'alles' || (filter === 'automatisch' ? item.automatisch === true : item.automatisch !== true))
  return <main className={styles.scherm}>
    <ComponentCard title={<h2>Bibliotheek <span className="fw-300"><i>Films en afleveringen voor je mediaspeler</i></span></h2>} toolbox zonderSluiten>
      <div className="panel-content">
        <div className={`alert alert-success border-0 border-start border-4 border-success bg-success bg-opacity-10 text-body ${styles.intro}`}>
          <p className="mb-1">Wat hier staat, verschijnt in Jellyfin, Kodi of Emby tussen je eigen films. Er wordt niets vooraf gedownload: pas bij afspelen streamt de server van Usenet.</p>
          <p className="mb-1"><strong>Waarom:</strong> zo kijk je alles vanuit je eigen mediaspeler zonder schijfruimte te gebruiken.</p>
          <p className="mb-0">De map en het serveradres stel je in bij <a href="#/instellingen?tab=bibliotheek">Instellingen → Bibliotheek</a>.</p>
        </div>
        {lijst.isPending && <p role="status">Bibliotheek laden…</p>}
        {lijst.isError && <Alert variant="warning">{lijst.error.message || 'De bibliotheek kon niet worden geladen.'}</Alert>}
        {verwijderen.isError && <Alert variant="danger">{verwijderen.error.message}</Alert>}
        {lijst.data && <ComponentCard title={<h2>Inhoud</h2>} toolbox zonderSluiten>
          <div className="panel-content">
            {lijst.data.length === 0 ? <p className="mb-0">Er staan nog geen films of afleveringen in de bibliotheek.</p> : <>
              <Form.Select size="sm" className="w-auto mb-3" aria-label="Tonen" value={filter} onChange={e => zetFilter(e.target.value as typeof filter)}>
                <option value="alles">Alles</option><option value="automatisch">Automatisch</option><option value="zelf">Zelf toegevoegd</option>
              </Form.Select>
              {zichtbaar.length === 0 ? <p className="mb-0">Geen items in deze filter.</p> : <Table hover responsive className="align-middle mb-0">
                <thead><tr><th>Titel</th><th>Toegevoegd</th><th>Hoe</th><th><span className="visually-hidden">Acties</span></th></tr></thead>
                <tbody>{zichtbaar.map(item => <tr key={item.nzbId}>
                  <td className="text-break"><strong>{item.titel}</strong><div className="small text-muted">{item.pad}</div></td>
                  <td className="text-nowrap">{new Date(item.toegevoegd).toLocaleString('nl-NL')}</td>
                  <td><Badge bg={item.automatisch ? 'info' : 'secondary'}>{item.automatisch ? 'Automatisch' : 'Zelf toegevoegd'}</Badge></td>
                  <td className="text-end"><Button size="sm" variant="outline-danger" onClick={() => verwijderen.mutate(item.nzbId)} disabled={verwijderen.isPending}>Verwijderen</Button></td>
                </tr>)}</tbody>
              </Table>}
            </>}
          </div>
        </ComponentCard>}
      </div>
    </ComponentCard>
  </main>
}
