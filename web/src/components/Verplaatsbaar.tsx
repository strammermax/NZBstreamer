// Panelen die je aan hun titelbalk omhoog, omlaag of naar de andere kolom sleept; de indeling staat in een cookie.
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Col, Row } from 'react-bootstrap'
import Sortable from 'sortablejs'
import { leesKoekje, zetKoekje } from '@/helpers/koekje'

type Kolom = { naam: string; breedte: { xs?: number; lg?: number; xxl?: number }; standaard: string[]; className?: string }
type Props = { opslag: string; kolommen: Kolom[]; blokken: Record<string, ReactNode> }
type Indeling = Record<string, string[]>

function lees(opslag: string): Indeling {
  try {
    const waarde = JSON.parse(leesKoekje(opslag) || '{}') as unknown
    return waarde && typeof waarde === 'object' && !Array.isArray(waarde) ? (waarde as Indeling) : {}
  } catch {
    return {}
  }
}

// Bewaarde plek per blok; blokken zonder bewaarde plek komen in hun standaardkolom achteraan.
function verdeel(bewaard: Indeling, kolommen: Kolom[], namen: string[]): Indeling {
  const uit: Indeling = {}
  const geplaatst = new Set<string>()
  for (const k of kolommen) {
    const lijst = Array.isArray(bewaard[k.naam]) ? bewaard[k.naam] : []
    uit[k.naam] = lijst.filter((n) => namen.includes(n) && !geplaatst.has(n) && geplaatst.add(n))
  }
  for (const k of kolommen) uit[k.naam].push(...k.standaard.filter((n) => namen.includes(n) && !geplaatst.has(n) && geplaatst.add(n)))
  return uit
}

const Verplaatsbaar = ({ opslag, kolommen, blokken }: Props) => {
  const [bewaard, setBewaard] = useState(() => lees(opslag))
  const houder = useRef<HTMLDivElement>(null)
  const indeling = verdeel(bewaard, kolommen, Object.keys(blokken))

  useEffect(() => {
    const lijsten = [...(houder.current?.querySelectorAll<HTMLElement>('[data-kolom]') ?? [])]
    const sortables = lijsten.map((lijst) =>
      Sortable.create(lijst, {
        group: opslag,
        handle: '.panel-hdr, .card-header, .sleepgreep',
        filter: 'button, a, input, select',
        preventOnFilter: false,
        animation: 150,
        emptyInsertThreshold: 30,
        onEnd: ({ item, from, to, oldIndex, newIndex }) => {
          if (oldIndex === undefined || (from === to && oldIndex === newIndex)) return
          const nieuw = Object.fromEntries(
            lijsten.map((l) => [l.dataset.kolom!, [...l.children].map((el) => (el as HTMLElement).dataset.blok!)]),
          )
          // Sortable heeft het element al verplaatst; zet het terug, zodat React zelf de indeling regelt.
          to.removeChild(item)
          from.insertBefore(item, from.children[oldIndex] ?? null)
          setBewaard(nieuw)
          zetKoekje(opslag, JSON.stringify(nieuw))
        },
      }),
    )
    return () => sortables.forEach((s) => s.destroy())
  }, [opslag])

  return (
    <Row className="g-3 verplaatsbaar" ref={houder}>
      {kolommen.map((k) => (
        <Col key={k.naam} {...k.breedte} className={`min-w-0 ${k.className ?? ''}`}>
          <div className="verplaats-kolom" data-kolom={k.naam}>
            {indeling[k.naam].map((naam) => (
              <div key={naam} data-blok={naam}>{blokken[naam]}</div>
            ))}
          </div>
        </Col>
      ))}
    </Row>
  )
}

export default Verplaatsbaar
