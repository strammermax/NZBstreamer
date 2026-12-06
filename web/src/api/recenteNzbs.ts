const SLEUTEL = 'nzbstreamer.recentNzb'

export interface RecenteNzb { id: string; naam: string }

export function leesRecenteNzbs(): RecenteNzb[] {
  try { return JSON.parse(localStorage.getItem(SLEUTEL) || '[]') as RecenteNzb[] } catch { return [] }
}

export function bewaarRecenteNzb(item: RecenteNzb) {
  const lijst = [item, ...leesRecenteNzbs().filter(x => x.id !== item.id)].slice(0, 10)
  try { localStorage.setItem(SLEUTEL, JSON.stringify(lijst)) } catch {}
}
