import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { describe, expect, it } from 'vitest'
import type { NzbInfo } from '@/api/typen'
import Boeken from './Boeken'
import Muziek from './Muziek'

const nzb: NzbInfo = { id: 'release-1', bestanden: [{ naam: 'Dune.pdf', grootte: 100, segmenten: 1, ontbrekend: 0 }], video: null, wachtwoord: false }
const renderMetQuery = (element: ReactNode) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{element}</QueryClientProvider>)

describe('boek- en muziekreleases', () => {
  it('meldt wanneer er geen boekbestanden in de release zitten', () => {
    renderMetQuery(<Boeken nzb={{ ...nzb, bestanden: [{ naam: 'readme.nfo', grootte: 10, segmenten: 1, ontbrekend: 0 }] }} hoes="/poster" laden={false} mislukt={false} />)
    expect(screen.getByText('Geen losse boeken gevonden. Download de release met DDL.')).toBeVisible()
  })

  it('meldt wanneer er geen afspeelbare audiobestanden zijn', () => {
    renderMetQuery(<Muziek nzb={{ ...nzb, bestanden: [{ naam: 'cover.jpg', grootte: 10, segmenten: 1, ontbrekend: 0 }] }} hoes="/poster" laden={false} mislukt={false} />)
    expect(screen.getByText('Geen afspeelbare muziekbestanden gevonden. Download de release met DDL.')).toBeVisible()
  })
})
