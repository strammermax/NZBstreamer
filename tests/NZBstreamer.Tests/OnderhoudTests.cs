using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Server;
using NZBstreamer.Core.Spotnet;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Tests;

public sealed class OnderhoudTests
{
    [Test]
    public void FilterprofielenZijnPersoonlijkEnGevalideerd()
    {
        var map=Directory.CreateTempSubdirectory("filters-").FullName;
        try
        {
            var users=new GebruikersOpslag(map);var user=users.EersteGebruiker("beheer","een-lang-wachtwoord",IPAddress.Loopback,null,[],new ReleaseVoorkeur()).Gebruiker!;
            var set=new FilterProfielen("films",[new FilterProfiel("films","Films",Categorie:0,Veld:"titel",MinimumCijfer:7.5)]);
            Assert.That(users.BewaarFilterProfielen(user.Id,set),Is.True);
            var actual=users.LeesFilterProfielen(user.Id);Assert.That(actual.ActiefId,Is.EqualTo("films"));Assert.That(actual.Profielen.Single(),Is.EqualTo(set.Profielen.Single()));
            Assert.That(users.BewaarFilterProfielen(user.Id,new FilterProfielen("ontbreekt",[])),Is.False);
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(map,true);}
    }

    [Test]
    public async Task WisRouteVereistBevestigingEnLeegtAlleenGekozenOnderdeel()
    {
        var map=Directory.CreateTempSubdirectory("wissen-").FullName;
        try
        {
            await using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseSetting("Data",map).UseSetting("SpotSyncMinuten","0"));
            using var client=factory.CreateClient();
            using var voor=await client.GetAsync("/api/onderhoud/wissen");Assert.That(voor.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            using var fout=await client.PostAsJsonAsync("/api/onderhoud/wissen",new{onderdelen=new[]{"spots"},bevestiging="nee"});Assert.That(fout.StatusCode,Is.EqualTo(HttpStatusCode.BadRequest));
            using var goed=await client.PostAsJsonAsync("/api/onderhoud/wissen",new{onderdelen=new[]{"spots"},bevestiging="WISSEN"});Assert.That(goed.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            var status=await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/onderhoud/wissen");Assert.That(status.GetProperty("spots").GetProperty("items").GetInt32(),Is.Zero);
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(map,true);}
    }
}
