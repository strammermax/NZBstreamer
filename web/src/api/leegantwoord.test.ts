import { afterEach, expect, test, vi } from 'vitest'
import { api } from './client'

afterEach(() => vi.unstubAllGlobals())

// De server antwoordt bij opslaan met 204 zonder inhoud; dat mag geen JSON-fout geven.
test('opslaan met 204 slaagt', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => new Response(null, { status: 204 })))
  const waarden = { periodeDagen: 30, afbeeldingen: true, beschrijvingen: false, reacties: false, syncMinuten: 5 }
  await expect(api.achtergrondInstellingenOpslaan(waarden)).resolves.toEqual(waarden)
  await expect(api.pluginStatusInstellen('ondertitels', false)).resolves.toBeUndefined()
})
