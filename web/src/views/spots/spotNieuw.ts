export function isNieuweSpot(datum: string, nu = Date.now()): boolean {
  const tijd = Date.parse(datum)
  return Number.isFinite(tijd) && tijd <= nu + 60_000 && tijd >= nu - 24 * 60 * 60 * 1000
}
