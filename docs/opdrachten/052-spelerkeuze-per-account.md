# Opdracht 052 — Keuze van externe spelers bij het account (Claude, na 050; niet voor Codex)

Nu bewaart de webclient de keuze per apparaat (`web/src/schermen/speler/externeSpelers.ts`), waardoor IINA, Infuse en
MX Player niet vanaf een andere computer aan te zetten zijn.

- Keuze per gebruiker op de server (`/api/ik/instellingen`); zonder accounts één gedeelde keuze.
- Tabel onder Instellingen → Speler: alle schakelaars te bedienen.
- Videospeler toont de aangezette spelers die op het huidige apparaat werken.
- Bestaande keuze op een apparaat eenmalig overnemen.
