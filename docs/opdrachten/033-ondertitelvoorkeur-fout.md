# Opdracht 033: fout in de ondertitelvoorkeur (uit 028)

**Voor:** Codex (alleen `web/`). Klein; mag tussendoor.

In `Speler.tsx` (`kiesOndertitel`) wordt bij elke ondertitel die niet `nl` is de voorkeur `en` bewaard, ook bij Duits,
Frans of een onbekende taal. Gewenst: alleen bij `nl` of `en` de voorkeurstaal aanpassen; bij een andere taal geldt de
keuze alleen nu en blijft de bewaarde voorkeur zoals hij was.

Test: Duitse of onbekende ondertitel kiezen laat de opgeslagen voorkeur ongemoeid.

`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.
