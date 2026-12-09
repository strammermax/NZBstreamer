import type { MenuItemType } from '@/types/layout'

// teller: sleutel in /api/spots/aantallen (nieuw in de laatste 24 uur)
const icoon = (naam: string) => `/icons/sprite.svg#${naam}`
const categorie = (key: string, label: string, naam: string, kleur: string, teller: string, url = `/?categorie=${key}`): MenuItemType =>
  ({ key, label, icon: icoon(naam), kleur, teller, url })

const instellingen = [
  ['verbindingen', 'Verbindingen'], ['achtergrond', 'Achtergrond'], ['geblokkeerd', 'Geblokkeerd'], ['release', 'Releasekeuze'],
  ['wachtwoorden', 'Wachtwoorden'], ['speler', 'Speler'], ['posters', 'Posters (TMDB)'], ['controle', 'Usenet-controle'],
  ['bibliotheek', 'Bibliotheek'], ['downloadmap', 'Downloadmap'], ['updates', 'Updates'], ['weergave', 'Weergave'], ['sabnzbd', 'SABnzbd'], ['meenemen', 'Meenemen'],
  ['filters', 'Zoekprofielen'], ['onderhoud', 'Onderhoud'], ['wensmeldingen', 'Wensmeldingen'],
]

export const menuItems: MenuItemType[] = [
  { key: 'categorieen', label: 'Categorieën', isTitle: true },
  categorie('alles', 'Alles', 'globe', '#3b82f6', 'alles', '/'),
  categorie('beeld', 'Films', 'film', '#f97316', 'beeld'),
  categorie('series', 'Series', 'tv', '#8b5cf6', 'series'),
  categorie('muziek', 'Muziek', 'music', '#ec4899', 'muziek'),
  categorie('spellen', 'Spellen', 'target', '#10b981', 'spellen'),
  categorie('applicaties', 'Apps', 'monitor', '#0ea5e9', 'applicaties'),
  categorie('boeken', 'Boeken', 'book-open', '#f59e0b', 'boeken'),
  categorie('erotiek', 'Erotiek', 'eye-off', '#ef4444', 'erotiek'),
  { key: 'spot-toevoegen', label: 'Spot toevoegen', icon: icoon('plus-circle'), kleur: '#64748b', url: '/spot-toevoegen' },
  { key: 'downloads', label: 'Downloaded', icon: icoon('download'), kleur: '#64748b', url: '/downloads' },
  { key: 'werkruimte', label: 'Werkruimte', isTitle: true },
  { key: 'wensen', label: 'Wensenlijst', icon: '/icons/sprite.svg#heart', url: '/wensen' },
  { key: 'meldingen', label: 'Meldingen', icon: '/icons/sprite.svg#bell', url: '/meldingen' },
  { key: 'bibliotheek', label: 'Bibliotheek', icon: '/icons/sprite.svg#archive', url: '/bibliotheek' },
  { key: 'status', label: 'Server status', icon: '/icons/sprite.svg#activity', url: '/status' },
  { key: 'beheer', label: 'Beheer', isTitle: true },
  { key: 'gebruikers', label: 'Gebruikers', icon: '/icons/sprite.svg#users', url: '/gebruikers' },
  { key: 'plugins', label: 'Plugins', icon: '/icons/sprite.svg#package', children: [{ key: 'plugins-beheer', label: 'Overzicht en beheer', url: '/plugins' }] },
  { key: 'instellingen', label: 'Instellingen', icon: '/icons/sprite.svg#settings', children: instellingen.map(([id, label]) => ({ key: `instellingen-${id}`, label, url: id === 'verbindingen' ? '/instellingen' : `/instellingen?tab=${id}` })) },
]
