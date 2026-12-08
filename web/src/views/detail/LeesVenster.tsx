import { useEffect, useState, type CSSProperties } from 'react'
import { Modal } from 'react-bootstrap'
import BoekLezer from './BoekLezer'
import type { Open } from './openBoek'
import { leesVensterMaten } from '@/views/speler/components/vensterMaat'

const LeesVenster = ({ open, sluit }: { open: Open | null; sluit: () => void }) => {
  const [maten] = useState(leesVensterMaten)
  useEffect(() => () => { if (open?.url) URL.revokeObjectURL(open.url) }, [open])
  return (
    <Modal show={Boolean(open)} fullscreen={maten.lezer === 100 ? true : undefined} className="leesvenster" style={{ '--lees-breedte': `${maten.lezer}vw`, '--lees-hoogte': `${maten.lezer}vh` } as CSSProperties} onHide={sluit}>
      <Modal.Header closeButton><Modal.Title as="h2" className="h5 text-break">{open?.titel}</Modal.Title></Modal.Header>
      <Modal.Body className="p-0">
        {open?.url && <iframe src={open.url} title={open.titel} className="w-100 h-100 border-0" />}
        {open?.boek && <BoekLezer boek={open.boek} titel={open.titel} />}
      </Modal.Body>
    </Modal>
  )
}

export default LeesVenster
