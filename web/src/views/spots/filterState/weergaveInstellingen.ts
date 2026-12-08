import type { Categorie } from '../../../api/typen'

export const WEERGAVE_SLEUTEL = 'nzbstreamer.weergave'
export const WEERGAVE_EVENT = 'nzbstreamer:weergave'

export type Hoofdcategorie = 'beeld' | 'geluid' | 'spellen' | 'applicaties'
export type SpotWeergaveInstellingen = {
  versie: 1
  hoofdcategorieen: Record<Hoofdcategorie, boolean>
  subcategorieen: Record<Extract<Categorie, 'beeld' | 'series' | 'boeken' | 'erotiek'>, boolean>
  indeling: 'lijst' | 'kaarten'
  perPagina: 25 | 50 | 100 | 200
  gegroepeerd: boolean
  autoLaden: boolean
  toonBeschikbaarheid?: boolean
  toonPaneelMinimaliseren?: boolean
  toonPaneelVolledigScherm?: boolean
  kaartvelden: { imdb: boolean; reacties: boolean; grootte: boolean; afzender: boolean; datum: boolean; ster: boolean; nzb: boolean; ddl: boolean; speel: boolean; sab: boolean }
  verborgenKnoppen?: string[] // pluginknoppen (plugin/actie) die niet op de kaart staan
  lijstkolommen?: string[] // extra kolommen in de lijstweergave
  kolomvolgorde?: string[]
}

export const STANDAARD_WEERGAVE: SpotWeergaveInstellingen = {
  versie: 1,
  hoofdcategorieen: { beeld: true, geluid: true, spellen: true, applicaties: true },
  subcategorieen: { beeld: true, series: true, boeken: true, erotiek: true },
  indeling: 'kaarten',
  perPagina: 50,
  gegroepeerd: true,
  autoLaden: true,
  toonBeschikbaarheid: false,
  toonPaneelMinimaliseren: true,
  toonPaneelVolledigScherm: false,
  kaartvelden: { imdb: true, reacties: true, grootte: true, afzender: true, datum: true, ster: true, nzb: true, ddl: true, speel: true, sab: true },
}

export function leesWeergave(): SpotWeergaveInstellingen {
  try {
    const ruweWaarde = localStorage.getItem(WEERGAVE_SLEUTEL)
    if (ruweWaarde) {
      const waarde = JSON.parse(ruweWaarde) as Partial<SpotWeergaveInstellingen>
      if (waarde.versie !== 1) return STANDAARD_WEERGAVE
      return {
        versie: 1,
        hoofdcategorieen: { ...STANDAARD_WEERGAVE.hoofdcategorieen, ...waarde.hoofdcategorieen },
        subcategorieen: { ...STANDAARD_WEERGAVE.subcategorieen, ...waarde.subcategorieen },
        indeling: waarde.indeling === 'lijst' ? 'lijst' : 'kaarten',
        perPagina: [25, 50, 100, 200].includes(waarde.perPagina ?? 0) ? waarde.perPagina as SpotWeergaveInstellingen['perPagina'] : 50,
        gegroepeerd: typeof waarde.gegroepeerd === 'boolean' ? waarde.gegroepeerd : true,
        autoLaden: typeof waarde.autoLaden === 'boolean' ? waarde.autoLaden : true,
        toonBeschikbaarheid: waarde.toonBeschikbaarheid === true,
        toonPaneelMinimaliseren: waarde.toonPaneelMinimaliseren !== false,
        toonPaneelVolledigScherm: waarde.toonPaneelVolledigScherm === true,
        kaartvelden: { ...STANDAARD_WEERGAVE.kaartvelden, ...waarde.kaartvelden },
        verborgenKnoppen: Array.isArray(waarde.verborgenKnoppen) ? waarde.verborgenKnoppen : [],
        lijstkolommen: Array.isArray(waarde.lijstkolommen) ? waarde.lijstkolommen : [],
        kolomvolgorde: Array.isArray(waarde.kolomvolgorde) ? waarde.kolomvolgorde : [],
      }
    }
    return { ...STANDAARD_WEERGAVE, gegroepeerd: localStorage.getItem('nzbstreamer.spots.gegroepeerd') !== 'false' }
  } catch {
    return STANDAARD_WEERGAVE
  }
}

export function schrijfWeergave(waarde: SpotWeergaveInstellingen) {
  localStorage.setItem(WEERGAVE_SLEUTEL, JSON.stringify(waarde))
  window.dispatchEvent(new CustomEvent(WEERGAVE_EVENT, { detail: waarde }))
}

export const CATEGORIE_HOOFD: Record<Categorie, Hoofdcategorie> = {
  beeld: 'beeld', series: 'beeld', boeken: 'beeld', erotiek: 'beeld',
  muziek: 'geluid', spellen: 'spellen', applicaties: 'applicaties',
}

export const CATEGORIE_SUBCODE: Partial<Record<Categorie, string>> = { beeld: 'z0', series: 'z1', boeken: 'z2', erotiek: 'z3' }
const API_HOOFDCATEGORIE: Record<number, Hoofdcategorie> = { 0: 'beeld', 1: 'geluid', 2: 'spellen', 3: 'applicaties' }

export function zichtbareCategorie(categorie: Categorie, waarde: SpotWeergaveInstellingen) {
  return waarde.hoofdcategorieen[CATEGORIE_HOOFD[categorie]] && (CATEGORIE_SUBCODE[categorie] === undefined || waarde.subcategorieen[categorie as keyof SpotWeergaveInstellingen['subcategorieen']])
}

export function toonSpot(spot: { categorie: number; subCats: string[] }, waarde: SpotWeergaveInstellingen) {
  const hoofd = API_HOOFDCATEGORIE[spot.categorie]
  if (!hoofd || !waarde.hoofdcategorieen[hoofd]) return false
  const sub = Object.entries(CATEGORIE_SUBCODE).filter(([, code]) => spot.subCats.includes(code!))
  return sub.every(([categorie]) => waarde.subcategorieen[categorie as keyof SpotWeergaveInstellingen['subcategorieen']])
}

export function filteringActief(waarde: SpotWeergaveInstellingen) {
  return Object.values(waarde.hoofdcategorieen).some(aan => !aan) || Object.values(waarde.subcategorieen).some(aan => !aan)
}
