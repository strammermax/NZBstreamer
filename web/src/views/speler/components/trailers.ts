export interface BioscoopTrailer { youtube: string; titel: string; soort: string }

const SLEUTEL = 'nzbstreamer.trailers.gezien'

export function leesGezieneTrailers(): string[] {
  try {
    const waarde = JSON.parse(localStorage.getItem(SLEUTEL) ?? '[]') as unknown
    return Array.isArray(waarde) ? waarde.filter((id): id is string => typeof id === 'string').slice(-200) : []
  } catch { return [] }
}

export function bewaarGezieneTrailer(id: string): string[] {
  const gezien = [...new Set([...leesGezieneTrailers(), id])].slice(-200)
  try { localStorage.setItem(SLEUTEL, JSON.stringify(gezien)) } catch { /* Opslag kan in privémodus uitstaan. */ }
  return gezien
}

export const magTrailerStarten = (restSeconden: number | null | undefined) => restSeconden != null && restSeconden >= 120
