// Een NZB met alleen het gekozen bestand, gemaakt in de browser uit de volledige NZB.
// Zoeken op naam in het onderwerp: de server zet de lijst in een andere volgorde dan de NZB.
export function alleenBestand(xml: string, naam: string): string {
  const doc = new DOMParser().parseFromString(xml, 'application/xml')
  if (doc.querySelector('parsererror')) throw new Error('De NZB kon niet worden gelezen.')
  const bestanden = [...doc.documentElement.children].filter((e) => e.localName === 'file')
  const onderwerp = (e: Element) => e.getAttribute('subject') ?? ''
  let gevonden = bestanden.filter((e) => onderwerp(e).includes(`"${naam}"`))
  if (gevonden.length === 0) gevonden = bestanden.filter((e) => onderwerp(e).includes(naam))
  // Liever niets dan het verkeerde bestand.
  if (gevonden.length !== 1) throw new Error('Dit bestand is niet eenduidig in de NZB te vinden.')
  bestanden.forEach((bestand) => bestand !== gevonden[0] && bestand.remove())
  return new XMLSerializer().serializeToString(doc)
}
