export const INSTELLINGEN_TABS = [
  ['verbindingen', 'Verbindingen'], ['achtergrond', 'Achtergrond'], ['geblokkeerd', 'Geblokkeerd'], ['release', 'Releasekeuze'],
  ['wachtwoorden', 'Wachtwoorden'], ['speler', 'Speler'], ['posters', 'Posters (TMDB)'], ['controle', 'Usenet-controle'],
  ['bibliotheek', 'Bibliotheek'], ['downloadmap', 'Downloadmap'], ['updates', 'Updates'], ['weergave', 'Weergave'], ['sabnzbd', 'SABnzbd'], ['meenemen', 'Meenemen'],
  ['filters', 'Zoekprofielen'], ['onderhoud', 'Onderhoud'], ['wensmeldingen', 'Wensmeldingen'], ['meilisearch', 'Meilisearch'],
] as const
export type InstellingenTab = typeof INSTELLINGEN_TABS[number][0]
