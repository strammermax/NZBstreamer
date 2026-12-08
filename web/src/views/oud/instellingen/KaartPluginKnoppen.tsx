// Aan/uit voor de knoppen die plugins op de kaart zetten.
import { usePluginActies } from '../../../onderdelen/pluginActies'

const KaartPluginKnoppen = ({ verborgen, wijzig }: { verborgen: string[]; wijzig: (verborgen: string[]) => void }) =>
  usePluginActies('spot').map((a) => {
    const sleutel = `${a.plugin}/${a.id}`
    return (
      <label key={sleutel}>
        <span className="form-check form-switch d-inline-block mb-0 me-2 align-middle">
          <input role="switch" className="form-check-input" type="checkbox" checked={!verborgen.includes(sleutel)} onChange={(e) => wijzig(e.target.checked ? verborgen.filter((v) => v !== sleutel) : [...verborgen, sleutel])} />
        </span> Knop “{a.label}” (plugin)
      </label>
    )
  })

export default KaartPluginKnoppen
