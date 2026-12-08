export function paginaMetPaginatoets(toets: string, pagina: number, heeftMeer: boolean): number {
  if (toets === 'PageDown') return heeftMeer ? pagina + 1 : pagina
  if (toets === 'PageUp') return Math.max(1, pagina - 1)
  return pagina
}
