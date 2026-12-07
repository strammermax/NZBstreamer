import type { MenuItemType } from '../types/layout'
import { INSTELLINGEN_TABS } from '../../schermen/instellingen/tabs'
import { CATEGORIEEN } from '../../schermen/posters/categorieen'

const icoon = (naam: string) => `/icons/sprite.svg#${naam}`

export const menuItems: MenuItemType[] = [
  { key: 'categorieen', label: 'Categorieën', isTitle: true },
  { key: 'alles', label: 'Alles', url: '/', emoji: '🌐', categorie: '' },
  ...CATEGORIEEN.map((c): MenuItemType => ({ key: `categorie-${c.id}`, label: c.naam, url: `/?categorie=${c.id}`, emoji: c.icoon, categorie: c.id })),
  { key: 'werkruimte', label: 'Werkruimte', isTitle: true },
  { key: 'bibliotheek', label: 'Bibliotheek', url: '/bibliotheek', icon: icoon('archive') },
  { key: 'downloads', label: 'Downloads', url: '/downloads', icon: icoon('download') },
  { key: 'status', label: 'Overzicht', url: '/status', icon: icoon('activity') },
  { key: 'beheer', label: 'Beheer', isTitle: true },
  // De geïnstalleerde plugins komen er in de zijbalk onder.
  { key: 'plugins', label: 'Plugins', icon: icoon('package'), children: [{ key: 'plugins-beheer', label: 'Overzicht en beheer', url: '/plugins' }] },
  { key: 'instellingen', label: 'Instellingen', icon: icoon('settings'), children: INSTELLINGEN_TABS.map(([id, label]) => (
    { key: `instellingen-${id}`, label, url: id === 'verbindingen' ? '/instellingen' : `/instellingen?tab=${id}` })) },
]
