// Filterbalk boven de posterwand. Alles staat in het adres, dus terugbladeren houdt de keuze vast.
import { useSearchParams } from 'react-router'
import { Badge, Button, Dropdown, Form } from 'react-bootstrap'
import JaarKiezer from './JaarKiezer'
import { filterGroep, filterLabel, type SubFilter } from './filters'

const SORTERINGEN: [string, string][] = [
  ['datum-desc', 'Nieuwste eerst'], ['datum-asc', 'Oudste eerst'], ['titel-asc', 'Titel A–Z'], ['titel-desc', 'Titel Z–A'],
  ['grootte-desc', 'Grootste eerst'], ['grootte-asc', 'Kleinste eerst'], ['afzender-asc', 'Spotter A–Z'], ['afzender-desc', 'Spotter Z–A'],
  ['score-desc', 'Hoogste cijfer'], ['score-asc', 'Laagste cijfer'],
]
const GROEPEN = ['Resolutie', 'Taal/ondertitels', 'Genre', 'Formaat', 'Bron', 'Overig']

type Props = {
  subfilters: SubFilter[]
  gegroepeerd: boolean
  zetGegroepeerd: (aan: boolean) => void
  indeling: 'lijst' | 'kaarten'
  zetIndeling: (indeling: 'lijst' | 'kaarten') => void
  favorieteSpotters: boolean
  alleenSeries: boolean
}

const FilterBalk = ({ subfilters, gegroepeerd, zetGegroepeerd, indeling, zetIndeling, favorieteSpotters, alleenSeries }: Props) => {
  const [adres, zetAdres] = useSearchParams()
  const jaarInAdres = adres.get('jaar') ?? ''

  const zet = (naam: string, waarde: string) => {
    const nieuw = new URLSearchParams(adres)
    if (waarde) nieuw.set(naam, waarde)
    else nieuw.delete(naam)
    zetAdres(nieuw, { replace: true })
  }
  const gekozen = (adres.get('subfilters') ?? '').split(',').filter(Boolean)
  const actief = subfilters.filter((f) => gekozen.includes(f.id))
  const wissel = (id: string) => zet('subfilters', (gekozen.includes(id) ? gekozen.filter((g) => g !== id) : [...gekozen, id]).join(','))
  const bewaard = adres.get('bewaard') === 'true'

  return (
    <div className="mb-3">
      <div className="d-flex flex-wrap align-items-center gap-2">
      {/* per soort filter een uitklaplijst; je kunt er meerdere aanvinken */}
      <div className="d-contents">
        {GROEPEN.map((groep) => {
          const filters = subfilters.filter((f) => filterGroep(f) === groep)
          if (filters.length === 0) return null
          const aantal = filters.filter((f) => gekozen.includes(f.id)).length
          return (
            <Dropdown key={groep} autoClose="outside">
              <Dropdown.Toggle size="sm" variant={aantal ? 'primary' : 'outline-primary'}>
                {groep} {aantal > 0 && <Badge bg="light" text="dark">{aantal}</Badge>}
              </Dropdown.Toggle>
              <Dropdown.Menu className={filters.length > 12 ? 'filter-menu filter-menu-breed' : 'filter-menu'} renderOnMount={false}>
                {filters.map((f) => (
                  <Dropdown.Item key={f.id} as="button" type="button" active={gekozen.includes(f.id)} aria-pressed={gekozen.includes(f.id)} onClick={() => wissel(f.id)}>
                    {gekozen.includes(f.id) && <span aria-hidden="true">✓ </span>}
                    {filterLabel(f)}
                  </Dropdown.Item>
                ))}
              </Dropdown.Menu>
            </Dropdown>
          )
        })}
      </div>
        <Form.Select size="sm" className="w-auto" aria-label="Sorteren" value={adres.get('sorteer') ?? 'datum-desc'} onChange={(e) => zet('sorteer', e.target.value)}>
          {SORTERINGEN.map(([waarde, naam]) => <option key={waarde} value={waarde}>{naam}</option>)}
        </Form.Select>
        <Form.Select size="sm" className="w-auto" aria-label="Zoeken in" value={adres.get('veld') ?? ''} onChange={(e) => zet('veld', e.target.value)}>
          <option value="">In alles</option>
          <option value="titel">In titel</option>
          <option value="spotter">In spotter</option>
        </Form.Select>
        <JaarKiezer waarde={jaarInAdres} kies={(jaar) => zet('jaar', jaar)} />
        <Form.Select size="sm" className="w-auto" aria-label="Beginletter" value={adres.get('beginletter') ?? ''} onChange={(e) => zet('beginletter', e.target.value)}>
          <option value="">Alle beginletters</option>
          {'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789#'.split('').map((letter) => <option key={letter} value={letter}>{letter === '#' ? 'Overig' : letter}</option>)}
        </Form.Select>
        <Button size="sm" variant={bewaard ? 'warning' : 'outline-secondary'} aria-pressed={bewaard} onClick={() => zet('bewaard', bewaard ? '' : 'true')}>★ Bewaard</Button>
        <Button size="sm" variant={favorieteSpotters ? 'warning' : 'outline-secondary'} aria-pressed={favorieteSpotters} onClick={() => zet('favorieteSpotters', favorieteSpotters ? '' : 'true')}>★ Spotters</Button>
        {!adres.get('categorie') && <Form.Check type="switch" id="filter-alleen-series" className="mb-0" label="Toon alleen series" checked={alleenSeries} onChange={(e) => zet('alleenSeries', e.target.checked ? 'true' : '')} />}
        <Form.Check type="switch" id="filter-versies" className="mb-0" label="Samenvoegen" title="Versies van dezelfde titel samenvoegen" checked={gegroepeerd} onChange={(e) => zetGegroepeerd(e.target.checked)} />
        {/* het pictogram toont waar je naartoe wisselt */}
        <Button size="sm" variant="outline-primary" className="ms-auto" title={indeling === 'lijst' ? 'Toon als kaarten' : 'Toon als lijst'} aria-label={indeling === 'lijst' ? 'Toon als kaarten' : 'Toon als lijst'} onClick={() => zetIndeling(indeling === 'lijst' ? 'kaarten' : 'lijst')}>
          <svg className="sa-icon knop-icoon" aria-hidden="true"><use href={`/icons/sprite.svg#${indeling === 'lijst' ? 'grid' : 'list'}`}></use></svg>
        </Button>
      </div>

      {actief.length > 0 && (
        <div className="d-flex flex-wrap gap-2 mt-2">
          {actief.map((f) => <Button key={f.id} size="sm" variant="primary" aria-label={`Filter ${filterLabel(f)} verwijderen`} onClick={() => wissel(f.id)}>{filterLabel(f)} ✕</Button>)}
          <Button size="sm" variant="link" onClick={() => zet('subfilters', '')}>Alles wissen</Button>
        </div>
      )}
    </div>
  )
}

export default FilterBalk
