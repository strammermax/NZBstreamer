import { useEffect, useRef } from 'react'

interface YouTubePlayerEvent { data: number }
interface YouTubePlayer {
  destroy(): void
}
interface YouTubeApi {
  PlayerState: { ENDED: number }
  Player: new (element: HTMLElement, opties: {
    host: string
    videoId: string
    playerVars: { autoplay: number; rel: number; playsinline: number }
    events: { onStateChange: (event: YouTubePlayerEvent) => void }
  }) => YouTubePlayer
}
declare global {
  interface Window { YT?: YouTubeApi; onYouTubeIframeAPIReady?: () => void }
}

let apiLaden: Promise<void> | null = null
function laadApi() {
  if (window.YT?.Player) return Promise.resolve()
  if (!apiLaden) apiLaden = new Promise((resolve, reject) => {
    const eerder = window.onYouTubeIframeAPIReady
    window.onYouTubeIframeAPIReady = () => { eerder?.(); resolve() }
    const script = document.createElement('script')
    script.src = 'https://www.youtube.com/iframe_api'
    script.onerror = () => { apiLaden = null; reject(new Error('YouTube kon niet worden geladen.')) }
    document.head.append(script)
  })
  return apiLaden
}

export function YouTubeTrailer({ id, titel, onEinde, onFout }: { id: string; titel: string; onEinde: () => void; onFout: () => void }) {
  const plek = useRef<HTMLDivElement>(null)
  const einde = useRef(onEinde)
  const fout = useRef(onFout)
  useEffect(() => { einde.current = onEinde; fout.current = onFout }, [onEinde, onFout])
  useEffect(() => {
    let weg = false
    let speler: YouTubePlayer | undefined
    void laadApi().then(() => {
      if (weg || !plek.current || !window.YT) return
      speler = new window.YT.Player(plek.current, {
        host: 'https://www.youtube-nocookie.com', videoId: id,
        playerVars: { autoplay: 1, rel: 0, playsinline: 1 },
        events: { onStateChange: event => { if (event.data === window.YT?.PlayerState.ENDED) einde.current() } },
      })
    }).catch(() => { if (!weg) fout.current() })
    return () => { weg = true; speler?.destroy() }
  }, [id])
  return <div className="ratio ratio-16x9" aria-label={`Trailer: ${titel}`}><div ref={plek} /></div>
}
