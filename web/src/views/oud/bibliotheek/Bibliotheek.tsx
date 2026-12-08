import { useMemo, useState } from 'react'
import { createColumnHelper, getCoreRowModel, getFilteredRowModel, getPaginationRowModel, getSortedRowModel, useReactTable, type RowSelectionState, type SortingState } from '@tanstack/react-table'
import DataTable from '@/components/table/DataTable'
import DeleteConfirmationModal from '@/components/table/DeleteConfirmationModal'
import { toast } from 'react-toastify'
import TablePagination from '@/components/table/TablePagination'
import type { BibliotheekItem } from '../../../api/typen'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../../api/client'
import styles from '../instellingen/Instellingen.module.css'
import ComponentCard from '@/components/ComponentCard'
import { Alert, Badge, Button, Form, InputGroup } from 'react-bootstrap'

const kolom = createColumnHelper<BibliotheekItem>()

// De afbeelding komt van de beste spot van dezelfde film of aflevering.
function Beeld({ groep }: { groep?: string | null }) {
  const spot = useQuery({ queryKey: ['spot-beste', groep], queryFn: () => api.spotBeste(groep!), enabled: Boolean(groep), retry: false, staleTime: 5 * 60_000 })
  const [mislukt, zetMislukt] = useState(false)
  return spot.data && !mislukt
    ? <img src={`/api/spots/${encodeURIComponent(spot.data.messageId)}/afbeelding?breedte=200`} alt="" loading="lazy" width={48} height={68} className="rounded object-fit-cover" onError={() => zetMislukt(true)} />
    : <span className="d-inline-flex align-items-center justify-content-center rounded bg-light" style={{ width: 48, height: 68 }} aria-hidden="true"><svg className="sa-icon"><use href="/icons/sprite.svg#film"></use></svg></span>
}

export function Bibliotheek() {
  const cache = useQueryClient()
  const [filter, zetFilter] = useState<'alles' | 'automatisch' | 'zelf'>('alles')
  const lijst = useQuery({ queryKey: ['bibliotheek'], queryFn: api.bibliotheek, retry: false })
  const [gekozen, setGekozen] = useState<RowSelectionState>({})
  const [teVerwijderen, zetTeVerwijderen] = useState<BibliotheekItem[]>([])
  const verwijderen = useMutation({
    // Na elkaar: de server schrijft bij elk item bestanden weg.
    mutationFn: async (items: BibliotheekItem[]) => { for (const item of items) await api.bibliotheekVerwijderen(item.nzbId); return items.length },
    onSuccess: aantalWeg => { setGekozen({}); toast.success(aantalWeg === 1 ? 'Verwijderd uit de bibliotheek.' : `${aantalWeg} items uit de bibliotheek verwijderd.`) },
    onSettled: () => { zetTeVerwijderen([]); return cache.invalidateQueries({ queryKey: ['bibliotheek'] }) },
  })
  const [soort, zetSoort] = useState<'' | 'Films/' | 'Series/'>('')
  const [dagen, zetDagen] = useState(0)
  const [zoek, zetZoek] = useState('')
  const [pagination, setPagination] = useState({ pageIndex: 0, pageSize: 10 })
  const [sorting, setSorting] = useState<SortingState>([{ id: 'toegevoegd', desc: true }])
  const naarBegin = () => setPagination(p => ({ ...p, pageIndex: 0 }))
  const gegevens = useMemo(() => {
    const vanaf = dagen ? Date.now() - dagen * 86_400_000 : 0
    return (lijst.data ?? []).filter(item => (filter === 'alles' || (filter === 'automatisch' ? item.automatisch === true : item.automatisch !== true))
      && item.pad.startsWith(soort) && (!vanaf || Date.parse(item.toegevoegd) >= vanaf))
  }, [lijst.data, filter, soort, dagen])
  const kolommen = [
    kolom.display({ id: 'kies', header: ({ table }) => <Form.Check aria-label="Alles op deze pagina kiezen" checked={table.getIsAllPageRowsSelected()} onChange={table.getToggleAllPageRowsSelectedHandler()} />, cell: ({ row }) => <Form.Check aria-label={`Kies ${row.original.titel}`} checked={row.getIsSelected()} onChange={row.getToggleSelectedHandler()} /> }),
    kolom.display({ id: 'beeld', header: () => <span className="visually-hidden">Afbeelding</span>, cell: ({ row }) => <Beeld groep={row.original.groep} /> }),
    kolom.accessor(item => `${item.titel} ${item.pad}`, { id: 'titel', header: 'Titel', cell: ({ row }) => <div className="text-break"><strong>{row.original.titel}</strong><div className="small text-muted">{row.original.pad}</div></div> }),
    kolom.accessor('toegevoegd', { header: 'Toegevoegd', cell: ({ row }) => <span className="text-nowrap">{new Date(row.original.toegevoegd).toLocaleString('nl-NL')}</span> }),
    kolom.accessor(item => item.automatisch ? 'Automatisch' : 'Zelf toegevoegd', { id: 'hoe', header: 'Hoe', cell: ({ row }) => <Badge bg={row.original.automatisch ? 'info' : 'secondary'}>{row.original.automatisch ? 'Automatisch' : 'Zelf toegevoegd'}</Badge> }),
    kolom.display({ id: 'acties', header: () => <span className="visually-hidden">Acties</span>, cell: ({ row }) => <div className="text-end"><Button size="sm" variant="outline-danger" onClick={() => zetTeVerwijderen([row.original])} disabled={verwijderen.isPending}>Verwijderen</Button></div> }),
  ]
  const tabel = useReactTable({
    data: gegevens,
    columns: kolommen,
    state: { globalFilter: zoek, pagination, sorting, rowSelection: gekozen },
    onRowSelectionChange: setGekozen,
    onPaginationChange: setPagination,
    onSortingChange: setSorting,
    getRowId: item => item.nzbId,
    getCoreRowModel: getCoreRowModel(),
    getSortedRowModel: getSortedRowModel(),
    getFilteredRowModel: getFilteredRowModel(),
    getPaginationRowModel: getPaginationRowModel(),
    globalFilterFn: 'includesString',
    autoResetPageIndex: false,
  })
  const aantal = tabel.getFilteredRowModel().rows.length
  // Alleen wat na zoeken en filteren nog zichtbaar is, wordt verwijderd.
  const selectie = tabel.getFilteredSelectedRowModel().rows.map(r => r.original)
  const { pageIndex, pageSize } = pagination
  // Na verwijderen kan de laatste pagina wegvallen.
  const laatste = Math.max(0, tabel.getPageCount() - 1)
  if (lijst.data && pageIndex > laatste) setPagination({ pageIndex: laatste, pageSize })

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
              <div className="d-flex flex-wrap gap-2 mb-3">
                <InputGroup className="flex-grow-1 w-auto">
                  <InputGroup.Text><svg className="sa-icon" aria-hidden="true"><use href="/icons/sprite.svg#search"></use></svg></InputGroup.Text>
                  <Form.Control type="search" placeholder="Zoeken op titel of pad…" aria-label="Zoeken" autoComplete="off" value={zoek} onChange={e => { zetZoek(e.target.value); naarBegin() }} />
                </InputGroup>
                <Form.Select className="w-auto" aria-label="Tonen" value={filter} onChange={e => { zetFilter(e.target.value as typeof filter); naarBegin() }}>
                  <option value="alles">Toegevoegd: alles</option><option value="automatisch">Automatisch</option><option value="zelf">Zelf toegevoegd</option>
                </Form.Select>
                <Form.Select className="w-auto" aria-label="Soort" value={soort} onChange={e => { zetSoort(e.target.value as typeof soort); naarBegin() }}>
                  <option value="">Films en series</option><option value="Films/">Films</option><option value="Series/">Series</option>
                </Form.Select>
                <Form.Select className="w-auto" aria-label="Periode" value={dagen} onChange={e => { zetDagen(Number(e.target.value)); naarBegin() }}>
                  <option value={0}>Elke periode</option><option value={1}>Laatste 24 uur</option><option value={7}>Laatste week</option><option value={30}>Laatste maand</option>
                </Form.Select>
                {selectie.length > 0 && <Button variant="danger" onClick={() => zetTeVerwijderen(selectie)} disabled={verwijderen.isPending}>Verwijderen ({selectie.length})</Button>}
              </div>
              <DataTable<BibliotheekItem> table={tabel} emptyMessage="Niets gevonden." />
              <TablePagination totalItems={aantal} start={aantal ? pageIndex * pageSize + 1 : 0} end={Math.min((pageIndex + 1) * pageSize, aantal)} itemsName="items" showInfo showPageLimit
                previousPage={tabel.previousPage} canPreviousPage={tabel.getCanPreviousPage()} pageCount={Math.max(1, tabel.getPageCount())} pageIndex={pageIndex}
                setPageIndex={tabel.setPageIndex} nextPage={tabel.nextPage} canNextPage={tabel.getCanNextPage()} pageSize={pageSize} onPageSizeChange={tabel.setPageSize} />
            </>}
          </div>
        </ComponentCard>}
      </div>
    </ComponentCard>
    <DeleteConfirmationModal show={teVerwijderen.length > 0} onHide={() => zetTeVerwijderen([])} onConfirm={() => { if (!verwijderen.isPending) verwijderen.mutate(teVerwijderen) }}
      selectedCount={teVerwijderen.length} modalTitle="Uit de bibliotheek verwijderen" confirmButtonText="Ja, verwijderen" cancelButtonText="Annuleren">
      {teVerwijderen.length === 1 ? <>Weet je zeker dat je <strong>{teVerwijderen[0].titel}</strong> wilt verwijderen?</> : <>Weet je zeker dat je {teVerwijderen.length} items wilt verwijderen?</>}
    </DeleteConfirmationModal>
  </main>
}
