// Laatst getoonde posterlijst (volgorde), voor Vorige/Volgende op de detailpagina.
let ids: string[] = []
export const onthoudLijst = (lijst: string[]) => { ids = lijst }
export function buren(id: string): { vorige?: string; volgende?: string } {
  const i = ids.indexOf(id)
  return i < 0 ? {} : { vorige: ids[i - 1], volgende: ids[i + 1] }
}
