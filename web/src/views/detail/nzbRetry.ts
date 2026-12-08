import { ApiFout } from '@/api/client'

// Herhaal netwerkfouten en tijdelijke serverproblemen; vaste 4xx-fouten hebben geen baat bij retries.
export function nzbOpnieuwProberen(poging: number, fout: Error): boolean {
  if (poging >= 2) return false
  if (!(fout instanceof ApiFout)) return true
  return fout.status === 408 || fout.status === 429 || fout.status >= 500
}
