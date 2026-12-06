// Nepdata tot de server-API er is. Zelfde vormen als de echte API (typen.ts).
import type { Categorie, FilmDetail, Reactie, FilmKaart, StreamStatus, Zoekvraag } from './typen'

const titels: [string, number, Categorie][] = [
  ['De Klokkenluider', 2026, 'beeld'], ['De Galeriehouder', 2026, 'beeld'], ['Kleigezicht', 2026, 'beeld'],
  ['Dinoredding', 2026, 'beeld'], ['Lied van Mezelf', 2025, 'muziek'], ['Sterrenstof', 2007, 'beeld'],
  ['Uitgangsprotocol', 2026, 'beeld'], ['Pas op voor Boiúna', 2026, 'beeld'], ['Een Kasteelkerst', 2026, 'beeld'],
  ['Spaweekend', 2026, 'beeld'], ['Harde Wraak', 1995, 'beeld'], ['Dagboek op Vakantie', 2026, 'beeld'],
  ['Noorderlicht', 2024, 'series'], ['De Haven', 2025, 'series'], ['Polderland', 2026, 'series'],
  ['Kookboek Zomer', 2026, 'boeken'], ['Racewereld', 2026, 'spellen'], ['Fotobewerker Pro', 2026, 'applicaties'],
]
const kwaliteiten = ['HD', 'x264', 'x265', '2160p', '1080p']
const kleuren = ['#7c2d12', '#1e3a8a', '#14532d', '#581c87', '#831843', '#134e4a', '#713f12']

function poster(titel: string, i: number) {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="200" height="300"><rect width="200" height="300" fill="${kleuren[i % kleuren.length]}"/><text x="100" y="150" fill="#fff" font-family="sans-serif" font-size="18" text-anchor="middle">${titel}</text></svg>`
  return `data:image/svg+xml,${encodeURIComponent(svg)}`
}

const alle: FilmKaart[] = titels.map(([titel, jaar, categorie], i) => ({
  id: `f${i + 1}`, titel, jaar, categorie, poster: poster(titel, i),
  kwaliteit: kwaliteiten[i % kwaliteiten.length],
  grootte: Math.round((0.4 + ((i * 37) % 220) / 10) * 1024 ** 3),
  beschikbaar: i % 7 !== 4,
  afzender: ['Ghost', 'Wasbeertje', 'sander', 'schoen'][i % 4],
  datum: new Date(Date.UTC(2026, 11, 6, 12) - i * 5 * 3_600_000).toISOString(),
}))

const wacht = (ms = 150) => new Promise(r => setTimeout(r, ms))

export async function films(v: Zoekvraag = {}): Promise<FilmKaart[]> {
  await wacht()
  const tekst = v.tekst?.trim().toLowerCase()
  const nu = Date.UTC(2026, 11, 6, 12)
  let lijst = alle.filter(f =>
    (!tekst || f.titel.toLowerCase().includes(tekst)) &&
    (!v.categorie || v.categorie === 'nieuw' || (v.categorie === 'laatste24' ? nu - Date.parse(f.datum) < 86_400_000 : f.categorie === v.categorie)))
  const richting = v.aflopend === false ? 1 : -1
  const sleutel = v.sorteer ?? 'leeftijd'
  lijst = [...lijst].sort((a, b) => richting * (sleutel === 'titel' ? b.titel.localeCompare(a.titel) : sleutel === 'grootte' ? a.grootte - b.grootte : Date.parse(a.datum) - Date.parse(b.datum)))
  return lijst
}

export async function aantallen(alleenLaatste24 = false): Promise<Record<Categorie, number>> {
  await wacht(50)
  const nu = Date.UTC(2026, 11, 6, 12)
  const r = { beeld: 0, series: 0, boeken: 0, muziek: 0, spellen: 0, applicaties: 0, erotiek: 0 }
  for (const f of alle) if (!alleenLaatste24 || nu - Date.parse(f.datum) < 86_400_000) r[f.categorie]++
  return r
}

export async function film(id: string): Promise<FilmDetail> {
  await wacht()
  const f = alle.find(x => x.id === id)
  if (!f) throw new Error('Niet gevonden')
  const nr = Number(id.slice(1))
  const stam = `${f.titel.replaceAll(' ', '.')}.${f.jaar}.1080p`
  return {
    ...f, duurMin: 95 + (nr * 7) % 60, genres: ['Actie', 'Drama'], imdb: 5 + (nr % 40) / 10, reacties: nr % 6,
    wachtwoord: nr % 3 === 0 ? `nep${nr}Ww` : undefined,
    beschrijving: `Titel: ${f.titel}\nJaar: ${f.jaar}\nGenres: Actie, Drama\n\nNepbeschrijving. De echte tekst komt straks uit de spot.\n\nhttps://www.imdb.com/title/tt0000000/`,
    nfo: `${stam}\n\nVideo : 1920x1080 @ 23.976 fps\nAudio : Engels DTS 5.1\nOndertitels : Nederlands, Engels`,
    bestanden: [
      ...Array.from({ length: 4 }, (_, i) => ({ naam: `${stam}.part0${i + 1}.rar`, grootte: Math.round(f.grootte / 4) })),
      { naam: `${stam}.par2`, grootte: 40_000 },
    ],
    imdbStemmen: 1000 + nr * 517, regisseur: 'Nep Regisseur', cast: ['Acteur Een', 'Actrice Twee', 'Acteur Drie'],
    trailerYoutube: nr % 2 ? 'aqz-KE-bpKQ' : undefined, naarSab: verzonden.has(id),
    reactieLijst: reactiesVan(id, nr),
    meerZoalsDit: alle.filter(x => x.categorie === f.categorie && x.id !== id).slice(0, 6),
    muziek: f.categorie === 'muziek' ? { nummers: Array.from({ length: 8 }, (_, i) => ({ nr: i + 1, titel: `Nummer ${i + 1}`, duurSec: 180 + i * 13 })) } : undefined,
    spel: f.categorie === 'spellen' ? { steamScore: 87, steamStemmen: 12_345, afbeeldingen: [poster('Beeld 1', 1), poster('Beeld 2', 2), poster('Beeld 3', 3)], steamUrl: 'https://store.steampowered.com/' } : undefined,
    releases: [
      { id: `${id}-a`, naam: `${f.titel.replaceAll(' ', '.')}.${f.jaar}.1080p.WEB.x264`, grootte: f.grootte, kwaliteit: f.kwaliteit },
      { id: `${id}-b`, naam: `${f.titel.replaceAll(' ', '.')}.${f.jaar}.720p.WEB.x264`, grootte: Math.round(f.grootte / 2), kwaliteit: '720p' },
    ],
  }
}

const voortgang = new Map<string, number>()
export async function streamStatus(releaseId: string): Promise<StreamStatus> {
  await wacht(100)
  const p = Math.min(100, (voortgang.get(releaseId) ?? 0) + 25)
  voortgang.set(releaseId, p)
  return p >= 100 ? { status: 'klaar', procent: 100 } : { status: 'bezig', procent: p }
}

const verzonden = new Set<string>()
const geplaatst = new Map<string, Reactie[]>()
const geblokkeerd = new Set<string>()
function reactiesVan(id: string, nr: number): Reactie[] {
  const basis = Array.from({ length: nr % 6 }, (_, i) => ({
    id: `${id}-r${i}`, afzender: ['Kijker', 'Filmfan', 'Ghost', 'Anoniem'][i % 4], datum: new Date(Date.UTC(2026, 11, 5, 10 + i)).toISOString(),
    tekst: i === 1 ? 'Kijker schreef:\n> Werkt prima, bedankt!\nKlopt, hier ook.' : i === 2 ? Array.from({ length: 30 }, (_, j) => `Lange regel ${j + 1}`).join('\n') : 'Werkt prima, bedankt!',
  }))
  return [...basis, ...(geplaatst.get(id) ?? [])]
}
export async function plaatsReactie(id: string, tekst: string): Promise<Reactie> {
  await wacht(100)
  const r = { id: `${id}-j${Date.now()}`, afzender: 'Jij', tekst, datum: new Date().toISOString(), jij: true }
  geplaatst.set(id, [...(geplaatst.get(id) ?? []), r])
  return r
}
export async function naarSab(id: string) { await wacht(100); verzonden.add(id) }
export async function blokkeer(afzender: string, aan: boolean) { await wacht(50); if (aan) geblokkeerd.add(afzender); else geblokkeerd.delete(afzender) }
export const isGeblokkeerd = (afzender: string) => geblokkeerd.has(afzender)
