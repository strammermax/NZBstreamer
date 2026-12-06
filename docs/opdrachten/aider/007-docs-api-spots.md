# Aider-opdracht 007 — API-documentatie spots (PvA 2.7)

Bewerk: docs/api-spots.md

Schrijf een NIEUW bestand `docs/api-spots.md` in het **Nederlands** (Markdown). Wijzig GEEN andere bestanden.
Gebruik ALLEEN de gegevens hieronder; verzin geen eindpunten, velden of statuscodes.

Opbouw: kop `# API: spots`, dan per eindpunt een kop `## METHODE pad`, een zin uitleg, een tabel met parameters
(naam | soort | uitleg) als die er zijn, en de mogelijke antwoorden als lijst.

Eindpunten:
- `GET /api/spots` — zoeken. Parameters: q (tekst, woorden met voorvoegsel), categorie (getal 0–3), sub (subcategorieën
  met komma, bijv. a9,b4), poster (exacte afzender), pagina (vanaf 1), perPagina (1–200, standaard 50),
  gegroepeerd (true = één rij per film/aflevering), groep (alle versies van één groep). Antwoord 200: { totaal, spots[] }.
- `GET /api/spots/sync` — status van het ophalen. 200: { bezig, laatste, hoogste, spots, nieuwLaatsteRonde, laatsteRonde, fout }.
- `POST /api/spots/sync` — nu ophalen. 202; 503 als er geen newsserver is ingesteld.
- `GET /api/spots/{messageId}` — volledige spot. 200; 404; 502 (newsserver); 503 (geen newsserver).
- `POST /api/spots/{messageId}/nzb` — NZB van de spot opslaan. 200 { id, bestanden, video, wachtwoord }; 404; 422 (bevat een programma, spot wordt verborgen); 502; 503.
- `GET /api/spots/{messageId}/afbeelding` — afbeelding. Parameter breedte (200 of 400). 200 (afbeelding); 404; 502; 503.
- `GET /api/spots/{messageId}/reacties` — reacties, oudste eerst. 200.
- `GET /api/spots/beste` — beste versie volgens de releasevoorkeur. Parameter groep (verplicht). 200; 404.
- `GET /api/spots/geblokkeerd` — geblokkeerde spotters. 200.
- `POST /api/spots/geblokkeerd` — blokkeren. Body { spotterId, poster, reden }. 204; 400.
- `DELETE /api/spots/geblokkeerd/{spotterId}` — blokkade opheffen. 204; 404.

Zet bovenaan één zin: "Alle paden beginnen bij de server, standaard http://localhost:8100. messageId en groep altijd URL-coderen."
Klaar = bestand bestaat. Commit lokaal met "Docs: API spots (Aider)". Niet pushen.
