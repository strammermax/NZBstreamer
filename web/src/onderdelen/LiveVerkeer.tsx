import { useQuery, useQueryClient } from '@tanstack/react-query'
import type { ApexOptions } from 'apexcharts'
import ApexChartClient from '@/components/client-wrappers/ApexChartClient'
import { haal } from '@/api/client'
import { useAanmelding } from '@/onderdelen/aanmelding'

type Meting = { meting: number; ontvangen: number; verzonden: number; meetreeks: string }
type Punt = { tijd: number; download: number; upload: number }
type Verkeer = { meting: Meting; punten: Punt[] }

const queryKey = ['live-verkeer'] as const
const mb = (waarde: number) => `${waarde.toLocaleString('nl-NL', { maximumFractionDigits: 2 })} MB/s`

const grafiekOpties = (compact: boolean): ApexOptions => ({
  chart: { animations: { enabled: false }, toolbar: { show: false }, sparkline: { enabled: compact } },
  colors: ['#198754', '#0d6efd'],
  stroke: { width: compact ? 1.5 : 2, curve: 'straight' },
  fill: { type: 'gradient', gradient: { opacityFrom: 0.3, opacityTo: 0.04 } },
  dataLabels: { enabled: false },
  legend: { show: !compact },
  xaxis: { type: 'datetime', labels: { datetimeUTC: false } },
  yaxis: { min: 0, labels: { formatter: mb } },
  tooltip: { shared: true, x: { format: 'HH:mm:ss' }, y: { formatter: mb } },
})
const compacteOpties = () => grafiekOpties(true)
const volledigeOpties = () => grafiekOpties(false)

export default function LiveVerkeer({ compact = false }: { compact?: boolean }) {
  const cache = useQueryClient()
  const { data: aanmelding } = useAanmelding()
  const magBekijken = aanmelding?.accountsAan === false || aanmelding?.rol === 'beheerder'
  const { data, isError } = useQuery({
    queryKey,
    enabled: magBekijken,
    refetchInterval: 2000,
    retry: false,
    queryFn: async ({ signal }): Promise<Verkeer> => {
      const meting = await haal<Meting>('/api/verbruik/live', { signal })
      const vorige = cache.getQueryData<Verkeer>(queryKey)
      const tijd = Date.now()
      if (!vorige || vorige.meting.meetreeks !== meting.meetreeks) return { meting, punten: [] }
      const seconden = (meting.meting - vorige.meting.meting) / 1000
      if (seconden <= 0) return vorige
      const punt = {
        tijd,
        download: (meting.ontvangen - vorige.meting.ontvangen) / seconden / 1_000_000,
        upload: (meting.verzonden - vorige.meting.verzonden) / seconden / 1_000_000,
      }
      return { meting, punten: [...vorige.punten.filter(p => p.tijd >= tijd - 120_000), punt].slice(-60) }
    },
  })

  if (!magBekijken) return null
  const punten = data?.punten ?? []
  const actueel = punten.at(-1)
  if (compact && (isError || !actueel)) return null
  const series = [
    { name: 'Download', data: punten.map(p => [p.tijd, p.download]) },
    { name: 'Upload', data: punten.map(p => [p.tijd, p.upload]) },
  ]

  return <section aria-label="Live download- en uploadsnelheid" className={compact ? 'd-flex align-items-center gap-2 me-2' : undefined}>
    {actueel && !isError && <div className={compact ? 'small text-nowrap' : 'd-flex flex-wrap gap-3 mb-2'}>
      <div className="text-success-emphasis">↓ Download {mb(actueel.download)}</div>
      <div className="text-primary-emphasis">↑ Upload {mb(actueel.upload)}</div>
    </div>}
    {isError ? <p className="text-muted mb-0">Live verkeer kon niet worden geladen.</p>
      : actueel ? <ApexChartClient type="area" height={compact ? 32 : 240} width={compact ? 100 : '100%'} series={series} getOptions={compact ? compacteOpties : volledigeOpties} />
        : <p className="text-muted mb-0">Verkeer meten…</p>}
  </section>
}
