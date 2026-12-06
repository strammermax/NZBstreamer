using System.Text.Json;
using System.Text.Json.Serialization;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Core.Spotnet;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SpotVolledig))]
public sealed partial class SpotJson : JsonSerializerContext;

/// <summary>
/// Na elke sync-ronde rustig vooraf ophalen wat de gebruiker aanzette (afbeeldingen, beschrijvingen, reactieteksten),
/// zodat openen en bladeren daarna direct gaat. Beperkt per ronde en met weinig verbindingen tegelijk.
/// </summary>
public sealed class SpotVoorlader(SpotIndex index, AfbeeldingCache afbeeldingen, Func<IOverzichtBron> koppen, Func<IArtikelBron> bodies, int perRonde = 500, int tegelijk = 2)
{
    /// <summary>Volledige spot: uit de database als die er is, anders van de newsserver (en dan bewaren).</summary>
    public async Task<SpotVolledig?> DetailAsync(string messageId, CancellationToken ct = default)
    {
        if (index.Detail(messageId) is { } json) return JsonSerializer.Deserialize(json, SpotJson.Default.SpotVolledig);
        var s = await SpotDetail.LeesAsync(koppen(), messageId, ct).ConfigureAwait(false);
        if (s is not null) await index.ZetDetailAsync(s.MessageId, JsonSerializer.Serialize(s, SpotJson.Default.SpotVolledig), ct).ConfigureAwait(false);
        return s;
    }

    /// <summary>
    /// Tekst waarin een RAR-wachtwoord kan staan, voor een NZB die uit een spot komt: eerst de spotbeschrijving,
    /// dan de reacties (nieuwste eerst: "Password: x" staat vaak in een late reactie). Alleen wat al in de database staat;
    /// null als de NZB niet uit een spot komt.
    /// </summary>
    public string? WachtwoordTekst(string nzbId)
    {
        if (index.SpotVanNzb(nzbId) is not { } spot) return null;
        var delen = new List<string>();
        if (index.Detail(spot) is { } json && JsonSerializer.Deserialize(json, SpotJson.Default.SpotVolledig) is { } s) delen.Add(s.Beschrijving);
        delen.AddRange(index.Reacties(spot).Select(r => r.Tekst).OfType<string>().Reverse());
        return string.Join('\n', delen);
    }

    public async Task RondeAsync(AchtergrondInstellingen inst, long sindsId, CancellationToken ct)
    {
        var opties = new ParallelOptions { MaxDegreeOfParallelism = tegelijk, CancellationToken = ct };
        var nieuw = inst.Afbeeldingen || inst.Beschrijvingen ? index.SpotsSinds(sindsId, perRonde) : [];
        if (inst.Beschrijvingen || inst.Afbeeldingen)
            await Parallel.ForEachAsync(nieuw, opties, async (id, c) =>
            {
                try
                {
                    if (inst.Beschrijvingen) await DetailAsync(id, c).ConfigureAwait(false);
                    if (inst.Afbeeldingen) await afbeeldingen.HaalAsync(id, 200, c).ConfigureAwait(false);
                }
                catch (Exception e) when (e is ArtikelNietGevonden or ArgumentException or InvalidDataException) { }
            }).ConfigureAwait(false);
        if (inst.Reacties)
            await Parallel.ForEachAsync(index.ReactiesZonderTekst(perRonde), opties, async (r, c) =>
                await index.ZetReactieAsync(await SpotReacties.VulAanAsync(koppen(), bodies(), r, c).ConfigureAwait(false), c).ConfigureAwait(false)).ConfigureAwait(false);
    }
}
