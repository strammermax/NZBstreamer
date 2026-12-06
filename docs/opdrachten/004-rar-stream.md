# Opdracht 004 — RAR (store) als zoekbare stream (PvA 1.6)

## Doel
De meeste films op Usenet zitten in een **meerdelig RAR-archief zonder compressie** ("store", -m0). Om te kunnen
streamen moeten we het videobestand daarin lezen als één zoekbare `Stream`, zonder uitpakken naar schijf.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Zet eerst `(bezig)` achter 1.6 in het PvA en commit dat.
- **Alleen** in `src/NZBstreamer.Core/Rar/` en `tests/NZBstreamer.Tests/Rar*.cs` (+ testdata in `tests/NZBstreamer.Tests/testdata/rar/`).
- Lokaal committen op `main`, **niet pushen**. Klaar = `pwsh build.ps1 -Snel` groen; meld het, Claude pusht.
- Geen NuGet-pakketten (moet Native AOT blijven, geen reflectie). Geen code van Start (Loek) of uit unrar-bronnen
  overnemen; formaatdocumentatie lezen mag (RAR 5 technote van rarlab, RAR 4 "technote.txt").

## Invoer
Een lijst zoekbare streams, één per volume, al in de juiste volgorde (`NzbDocument.Sorteer()` regelt dat;
in de server worden het `NzbStream`s, in tests `MemoryStream`/`FileStream`):
```csharp
public static class RarArchief
{
    /// Leest alleen de headers (weinig bytes per volume) en geeft de bestanden in het archief.
    public static Task<RarInhoud> LeesAsync(IReadOnlyList<Stream> volumes, CancellationToken ct = default);
}
public sealed record RarInhoud(IReadOnlyList<RarItem> Items);
public sealed record RarItem(string Naam, long Grootte, bool Opgeslagen /* methode store */, bool Versleuteld,
                             IReadOnlyList<RarStuk> Stukken);
public readonly record struct RarStuk(int Volume, long Positie, long Lengte);   // waar de data per volume staat
public static class RarStream { public static Stream Open(RarItem item, IReadOnlyList<Stream> volumes); }
```
- `RarStream.Open` geeft een **lees- en zoekbare** stream (Length = Grootte) die over de stukken heen leest.
- Alleen `Opgeslagen == true` en niet versleuteld kan gestreamd worden; anders `NotSupportedException`
  met een duidelijke Nederlandse melding (de server meldt dan "moet eerst downloaden").

## Ondersteunen
- **RAR 5** (signatuur `Rar!\x1A\x07\x01\x00`) en **RAR 4** (`Rar!\x1A\x07\x00`): main header, file header,
  split before/after vlaggen, service headers (bijv. CMT/QO) overslaan, end-of-archive.
- Namen: RAR5 UTF-8; RAR4 Unicode-naamveld als het er is. Pad-scheidingstekens normaliseren naar `/`.
- Versleutelde headers (RAR5 `-hp`): herkennen en `NotSupportedException`.
- Bestandsgrootte: uit de header; bij onbekend (RAR5 vlag) som van de stukken.

## Tests (NUnit)
- Kleine testarchieven (enkele KB) maken met de echte `rar` of `7z` (7-Zip kan RAR lezen, niet maken; gebruik
  `rar a -m0 -v20k` als die er is) en in `testdata/rar/` zetten, **plus** een script `testdata/rar/maak.ps1`
  waarmee ze opnieuw te maken zijn. Archieven voor RAR4 (`-ma4`) en RAR5, met 1 en met 3+ volumes,
  één met compressie (-m3), één met `-hp` wachtwoord (wachtwoord: `test`).
- Rondreis: inhoud gelijk aan het origineel; zoeken naar willekeurige posities (ook precies op volumegrenzen).
- Onvolledig/afgekapt volume → nette `InvalidDataException`.
- Leest alleen headers bij `LeesAsync`: test met een stream die telt hoeveel bytes gelezen zijn (< 64 KB per volume).
