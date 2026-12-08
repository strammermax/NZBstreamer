import type { MenuItemType } from '@/types/layout'

export const menuVoorRol = (items: MenuItemType[], gewoneGebruiker: boolean) =>
  items.filter(item => !(gewoneGebruiker && (item.key === 'gebruikers' || item.key === 'downloads')))
