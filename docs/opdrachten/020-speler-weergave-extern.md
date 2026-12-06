# Opdracht 020 — Webclient: speler in pagina/pop-up/tabblad + externe speler (PvA 5.2, clientkant)

## Doel
Zoals in Start: de gebruiker kiest waar de film speelt (in de pagina, als pop-up over de pagina, in een nieuw venster
of tabblad) en kan de stream met één klik in VLC of PotPlayer openen.

## Werkwijze
- Na 019. Eerst `(bezig: codex 020)` bij 5.2 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten. Geen serverwijzigingen nodig.

## Server (bestaat)
- `api.streamUrl(id)` en `api.mp4Url(id, …, start)` in `client.ts`: gewone HTTP-adressen met Range, ook bruikbaar voor VLC.
- Een gevonden RAR-wachtwoord onthoudt de server zelf (wachtwoordboek, 5.7): het adres zonder `?wachtwoord=` werkt daarna ook.

## Wat bouwen
1. **Weergave kiezen** (Instellingen → Speler, plus een klein menu in de speler):
   `pagina` (standaard, zoals nu) · `popup` (modaal over de huidige pagina, Esc/klik buiten = sluiten, video stopt) ·
   `venster` (`window.open` met afmetingen, alleen de speler) · `tabblad` (nieuw tabblad, alleen de speler).
   Bewaar de keuze in `localStorage` (alleen deze keuze; **nooit wachtwoorden**).
   Venster/tabblad = eigen route (bijv. `/speler/:id`) die zonder de rest van de layout rendert.
2. **Externe speler**: knoppen **"Open in VLC"** en **"Kopieer streamadres"**.
   - Adres = absoluut (`new URL(api.streamUrl(id), location.origin)`), **zonder wachtwoord**.
   - VLC: `vlc://<adres>`; PotPlayer: `potplayer://<adres>` (knop alleen tonen op Windows, `navigator.userAgent`).
   - Lukt het protocol niet (geen reactie): toon na het klikken de tip "Werkt de knop niet? Kopieer het adres en plak het
     in VLC → Media → Netwerkstream openen."
   - Kopiëren via `navigator.clipboard.writeText`, met melding "Gekopieerd".
   - Was er een wachtwoord nodig dat de gebruiker net invulde, dan eerst één keer in de browser laten afspelen
     (zodat de server het onthoudt); toon dan bij de knoppen: "Speel eerst kort af, dan werkt het adres ook in VLC."
3. Toegankelijk: knoppen met tekst of `aria-label`, focus terug naar de knop na sluiten van de pop-up.

## Tests (Vitest)
- Weergavekeuze wordt bewaard en gebruikt (popup opent modaal, Esc sluit en pauzeert).
- `venster`/`tabblad` roept `window.open` aan met de spelerroute.
- Externe adressen bevatten nooit `wachtwoord`.
- Kopiëren roept `clipboard.writeText` aan met het absolute adres.

## Niet doen
- Geen wachtwoord in een adres, link, `localStorage` of console.
- Geen wijzigingen buiten `web/`; `typen.ts` alleen lezen.
