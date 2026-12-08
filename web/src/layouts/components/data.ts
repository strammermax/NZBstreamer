import type { MenuItemType } from '@/types/layout'

// teller: sleutel in /api/spots/aantallen (nieuw in de laatste 24 uur)
const icoon = (naam: string) => `/icons/sprite.svg#${naam}`
const categorie = (key: string, label: string, naam: string, kleur: string, teller: string, url = `/?categorie=${key}`): MenuItemType =>
  ({ key, label, icon: icoon(naam), kleur, teller, url })

const instellingen = [
  ['verbindingen', 'Verbindingen'], ['achtergrond', 'Achtergrond'], ['geblokkeerd', 'Geblokkeerd'], ['release', 'Releasekeuze'],
  ['wachtwoorden', 'Wachtwoorden'], ['speler', 'Speler'], ['posters', 'Posters (TMDB)'], ['controle', 'Usenet-controle'],
  ['bibliotheek', 'Bibliotheek'], ['weergave', 'Weergave'], ['sabnzbd', 'SABnzbd'], ['meenemen', 'Meenemen'],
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
  { key: 'voorbeelden', label: 'Voorbeelden uit de template', isTitle: true },
  {
    key: 'dashboards',
    label: 'Dashboards',
    icon: '/icons/sprite.svg#trello',
    badge: { variant: 'danger', text: 'New' },
    children: [
      { key: 'control-center', label: 'Control Center', url: '/dashboards/control-center' },
      { key: 'subscription', label: 'Subscription & Billing', url: '/dashboards/subscription' },
      { key: 'marketing', label: 'Marketing & Sales', url: '/dashboards/marketing' },
      { key: 'project-management', label: 'Project Management', url: '/dashboards/project-management' },
    ],
  },
  {
    icon: '/icons/sprite.svg#home',
    key: 'blank-page',
    label: 'Blank Page',
    url: '/blank-page',
  },
  { key: 'layouts', label: 'Layouts', isTitle: true },
  {
    icon: '/icons/sprite.svg#slash',
    key: 'authentication-pages',
    label: 'Authentication Pages',
    children: [
      { key: 'login', label: 'Login', url: '/auth/login' },
      { key: 'register', label: 'Register', url: '/auth/register' },
      { key: 'forget-password', label: 'Forget Password', url: '/auth/forgot-password' },
      { key: '2fa', label: '2FA', url: '/auth/two-factor' },
      { key: 'lock-screen', label: 'Lock Screen', url: '/auth/lockscreen' },
    ],
  },

  {
    key: 'error-pages',
    icon: '/icons/sprite.svg#alert-triangle',
    label: 'Error Pages',
    children: [
      { key: '404-1', label: '404 Not Found', url: '/404' },
      { key: '404-2', label: '404 Not Found 2', url: '/error/404-2' },
      { key: '500', label: '500 Internal Server', url: '/error/500' },
    ],
  },
  {
    icon: '/icons/sprite.svg#user',
    key: 'user-profile',
    label: 'User Profile',
    url: '/user-profile',
  },
  {
    key: 'landing',
    label: 'Landing',
    icon: '/icons/sprite.svg#zap',
    url: '/landing',
    target: '_blank',
  },
  {
    key: 'error-iconography',
    icon: '/icons/sprite.svg#heart',
    label: 'Iconography',
    children: [
      { key: 'system-icon', label: 'System Icons', url: '/icons/system' },
      { key: 'font-awesome', label: 'FontAwesome', url: '/icons/font-awesome' },
      { key: 'smart-icon', label: 'Smart Admin Icons', url: '/icons/smart-admin' },
    ],
  },
  {
    key: 'tables',
    icon: '/icons/sprite.svg#table',
    label: 'Tables',
    children: [
      { key: 'basic-tables', label: 'Basic Tables', url: '/tables/basic' },
      { key: 'table-style-generator', label: 'Table Style Generator', url: '/tables/style-generator' },
    ],
  },
  { key: 'data-visualization', label: 'Layouts', isTitle: true },
  {
    key: 'tanstack-table',
    icon: '/icons/sprite.svg#database',
    label: 'TanStack Table',
    children: [
      { key: 'table-search', label: 'Table With Search', url: '/tanstack-tables/search' },
      { key: 'table-checkbox', label: 'Table With Checkbox', url: '/tanstack-tables/checkbox-select' },
      { key: 'table-delete-button', label: 'Table With Delete Buttons', url: '/tanstack-tables/delete-buttons' },
      { key: 'table-filters', label: 'Table With Filters', url: '/tanstack-tables/filters' },
      { key: 'table-sort', label: 'Table With Sorting', url: '/tanstack-tables/sorting' },
    ],
  },
]
