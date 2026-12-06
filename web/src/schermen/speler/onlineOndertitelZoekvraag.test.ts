import { describe, expect, it } from 'vitest'
import { bouwOndertitelZoekvraag } from './onlineOndertitelZoekvraag'

describe('online ondertitelzoekvraag', () => {
  it('bouwt een filmvraag uit metadata en release en bewaart identifiers', () => {
    expect(bouwOndertitelZoekvraag(
      { titel: 'Amélie & Co', jaar: 2001, tmdb: 123, imdb: 'tt0120737' },
      { id: 'release', video: 'Amelie.2001.1080p.WEB-DL.mkv', bestanden: [], wachtwoord: false },
    )).toEqual({ titel: 'Amélie & Co', jaar: 2001, tmdb: 123, imdb: 'tt0120737', release: 'Amelie.2001.1080p.WEB-DL.mkv', seizoen: undefined, aflevering: undefined })
  })

  it('herkent seizoen en aflevering uit een releasenaam', () => {
    expect(bouwOndertitelZoekvraag({}, {
      id: 'release', video: null, bestanden: [{ naam: 'Show.S03E07.1080p.WEB-DL.mkv', grootte: 1, segmenten: 1, ontbrekend: 0 }], wachtwoord: false,
    })).toEqual({ titel: 'Show', jaar: undefined, seizoen: 3, aflevering: 7, tmdb: undefined, imdb: undefined, release: 'Show.S03E07.1080p.WEB-DL.mkv' })
  })
})
