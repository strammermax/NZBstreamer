import type { NzbInfo } from '../../../api/typen'

export interface OndertitelContext {
  titel?: string
  jaar?: number
  tmdb?: number
  imdb?: string
  tvdb?: number
  seizoen?: number
  aflevering?: number
}

export interface OnlineOndertitelZoekvraag extends OndertitelContext {
  release?: string
  hash?: string
  talen?: string
}

export function releaseNaam(nzb: NzbInfo | null) {
  if (!nzb) return ''
  return nzb.video ?? nzb.bestanden.find(bestand => /\.(mkv|mp4|avi|m4v|mov|wmv)$/i.test(bestand.naam))?.naam ?? ''
}

export function leesRelease(naam: string) {
  const bestand = naam.split(/[\\/]/).at(-1) ?? naam
  const zonderExtensie = bestand.replace(/\.[a-z0-9]{2,5}$/i, '')
  const schoon = zonderExtensie.replace(/[._]+/g, ' ').replace(/\[[^\]]*\]/g, ' ').replace(/\s+/g, ' ').trim()
  const episode = /\bS(\d{1,2})\s*E(\d{1,2})\b|\b(\d{1,2})x(\d{1,2})\b/i.exec(schoon)
  const seizoen = episode ? Number(episode[1] ?? episode[3]) : undefined
  const aflevering = episode ? Number(episode[2] ?? episode[4]) : undefined
  const jaarMatch = /\b(19\d{2}|20\d{2})\b/.exec(schoon)
  const stop = episode?.index ?? jaarMatch?.index ?? /\b(?:2160p|1080p|720p|480p|WEB[- ]?DL|BluRay|x264|x265|H\.?265|H\.?264)\b/i.exec(schoon)?.index ?? schoon.length
  const titel = schoon.slice(0, stop).replace(/[\s-]+$/, '').trim() || schoon
  return { titel, ...(jaarMatch ? { jaar: Number(jaarMatch[1]) } : {}), ...(seizoen !== undefined ? { seizoen, aflevering } : {}) }
}

export function bouwOndertitelZoekvraag(context: OndertitelContext, nzb: NzbInfo | null): OnlineOndertitelZoekvraag {
  const release = releaseNaam(nzb)
  const parsed = leesRelease(release)
  return {
    titel: context.titel || parsed.titel || undefined,
    jaar: context.jaar ?? parsed.jaar,
    seizoen: context.seizoen ?? parsed.seizoen,
    aflevering: context.aflevering ?? parsed.aflevering,
    tmdb: context.tmdb,
    imdb: context.imdb,
    tvdb: context.tvdb,
    release: release || undefined,
  }
}
