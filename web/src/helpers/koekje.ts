// Kleine schermvoorkeuren in een cookie (een jaar geldig). Nooit geheimen: cookies gaan met elk verzoek mee.
export function leesKoekje(naam: string): string {
  const deel = document.cookie.split('; ').find((c) => c.startsWith(`${naam}=`))
  try {
    return deel ? decodeURIComponent(deel.slice(naam.length + 1)) : ''
  } catch {
    return ''
  }
}

export function zetKoekje(naam: string, waarde: string) {
  document.cookie = `${naam}=${encodeURIComponent(waarde)}; Max-Age=31536000; Path=/; SameSite=Lax`
}
