import { render, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import ComponentCard from './ComponentCard'
import { STANDAARD_WEERGAVE, schrijfWeergave } from '@/views/spots/filterState/weergaveInstellingen'

describe('ComponentCard knopvoorkeuren', () => {
  afterEach(() => vi.restoreAllMocks())

  it('toont standaard minimaliseren maar verbergt volledig scherm; voorkeuren werken meteen door', async () => {
    const waarden = new Map<string, string>()
    vi.stubGlobal('localStorage', {
      getItem: (sleutel: string) => waarden.get(sleutel) ?? null,
      setItem: (sleutel: string, waarde: string) => waarden.set(sleutel, waarde),
    } as unknown as Storage)
    const { container } = render(<ComponentCard title={<h2>Paneeltest</h2>} toolbox>Inhoud</ComponentCard>)
    expect(container.querySelector('[data-action="panel-collapse"]')).toBeVisible()
    expect(container.querySelector('[data-action="panel-fullscreen"]')).not.toBeInTheDocument()

    schrijfWeergave({ ...STANDAARD_WEERGAVE, toonPaneelMinimaliseren: false, toonPaneelVolledigScherm: true })

    await waitFor(() => expect(container.querySelector('[data-action="panel-collapse"]')).not.toBeInTheDocument())
    expect(container.querySelector('[data-action="panel-fullscreen"]')).toBeVisible()
  })
})
