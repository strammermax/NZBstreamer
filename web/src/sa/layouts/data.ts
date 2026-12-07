import type { MenuItemType } from '../types/layout'

const icoon = (naam: string) => `/icons/sprite.svg#${naam}`

export const menuItems: MenuItemType[] = [
  { key: 'werkruimte', label: 'Werkruimte', isTitle: true },
  { key: 'spots', label: 'Spots', url: '/', icon: icoon('film') },
  { key: 'bibliotheek', label: 'Bibliotheek', url: '/bibliotheek', icon: icoon('archive') },
  { key: 'downloads', label: 'Downloads', url: '/downloads', icon: icoon('download') },
  { key: 'status', label: 'Overzicht', url: '/status', icon: icoon('activity') },
  { key: 'beheer', label: 'Beheer', isTitle: true },
  { key: 'plugins', label: 'Plugins', url: '/plugins', icon: icoon('package') },
  { key: 'instellingen', label: 'Instellingen', url: '/instellingen', icon: icoon('settings') },
]
