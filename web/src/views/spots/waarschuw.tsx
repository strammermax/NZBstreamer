// Waarschuwing als popup; dezelfde melding van dezelfde spot stapelt niet.
import { toast } from 'react-toastify'

export function waarschuw(titel: string, tekst: string) {
  if (!tekst) return
  toast.warning(<div><strong className="d-block text-break">{titel}</strong>{tekst}</div>, { toastId: `${titel}|${tekst}`, autoClose: 10_000 })
}
