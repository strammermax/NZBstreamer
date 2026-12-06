# Opdracht 026 — Webclient: weergave-instellingen (PvA 3.7)

## Doel
De gebruiker bepaalt wat hij ziet: welke hoofdcategorieën en subcategorieën in de lijst staan, lijst of kaarten,
aantal per pagina, gegroepeerd of niet, en wat er op een kaart staat. Alleen de client; geen serverwijziging nodig.

## Werkwijze
- Na 025. Eerst `(bezig: codex 026)` bij 3.7 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.

## Wat er al is (server)
- `GET /api/spots?categorie=0..3&sub=a9,b4&gegroepeerd=true&perPagina=1..200` (zie `docs/api-spots.md`).
- Categorie- en subcategorienamen staan al in de client (spotlijst/filters); hergebruik die, geen nieuwe lijst verzinnen.

## Wat bouwen
1. **Instellingen → Weergave**:
   - Hoofdcategorieën aan/uit (Beeld, Geluid, Spellen, Applicaties); uitgezette verdwijnen uit de categoriekeuze.
   - Per hoofdcategorie subcategorieën verbergen (bijv. geen "Erotiek"): die worden **uitgesloten** in de lijst.
     De server kent alleen insluiten (`sub=`); sluit daarom in de client uit door de overgebleven subcategorieën als `sub=` te sturen
     als er iets verborgen is, of filter de opgehaalde pagina als dat eenvoudiger en correct is (tel dan niet mee in `totaal`:
     toon dan "ongeveer").
   - Standaardweergave: lijst of kaarten; aantal per pagina (25/50/100/200); gegroepeerd aan/uit.
   - Op kaarten tonen: IMDb-cijfer, reacties, grootte, afzender, datum (elk aan/uit).
2. Bewaren in `localStorage` onder één sleutel (`nzbstreamer.weergave`, JSON met versienummer). Geen gevoelige gegevens.
3. De spotlijst/posterwand gebruikt deze instellingen meteen (zonder herladen).
4. Knop **Standaard herstellen**.

## Tests (Vitest)
- Uitgezette hoofdcategorie verdwijnt uit de keuze; verborgen subcategorie komt niet in de lijst.
- Per-pagina en gegroepeerd gaan mee in de vraag aan `/api/spots`.
- Kaartvelden aan/uit; herstellen zet alles terug; kapotte localStorage-waarde → standaard.

## Niet doen
- Geen wijzigingen buiten `web/`; `typen.ts` alleen lezen.
