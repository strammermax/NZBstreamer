using System.Text.Json;
using System.Text.Json.Serialization;
using System.Diagnostics;
using System.Net;
using NZBstreamer.Core.Downloaden;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Core.Rar;
using NZBstreamer.Core.Spotnet;
using NZBstreamer.Core.Streamen;
using NZBstreamer.Core.Metadata;
using NZBstreamer.Server;

if (args.Contains("--wizard", StringComparer.OrdinalIgnoreCase))
{
    var dataIndex = Array.FindIndex(args, a => a.Equals("--Data", StringComparison.OrdinalIgnoreCase));
    var dataOptie = dataIndex >= 0 && dataIndex + 1 < args.Length ? args[dataIndex + 1] : null;
    var dataMap = dataOptie ?? args.FirstOrDefault(a => a.StartsWith("--Data=", StringComparison.OrdinalIgnoreCase))?.Split('=', 2)[1]
        ?? Path.Combine(AppContext.BaseDirectory, "data");
    var wizard = new InstallatieWizard(Console.In, Console.Out);
    var inrichtingIndex = Array.FindIndex(args, a => a.Equals("--inrichting", StringComparison.OrdinalIgnoreCase));
    var inrichtingPad = inrichtingIndex >= 0 && inrichtingIndex + 1 < args.Length ? args[inrichtingIndex + 1] : null;
    if (await wizard.ProbeerInrichtingBestandAsync(dataMap, inrichtingPad)) return;
    Environment.ExitCode = await wizard.UitvoerenAsync(dataMap);
    return;
}

var vroegeDataIndex = Array.FindIndex(args, a => a.Equals("--Data", StringComparison.OrdinalIgnoreCase));
var vroegeDataMap = vroegeDataIndex >= 0 && vroegeDataIndex + 1 < args.Length ? args[vroegeDataIndex + 1]
    : args.FirstOrDefault(a => a.StartsWith("--Data=", StringComparison.OrdinalIgnoreCase))?.Split('=', 2)[1]
        ?? Environment.GetEnvironmentVariable("Data") ?? Path.Combine(AppContext.BaseDirectory, "data");
var urlsOpgegeven = args.Any(a => a.Equals("--urls", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--urls=", StringComparison.OrdinalIgnoreCase))
    || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"));
if (!urlsOpgegeven && Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService())
{
    var modusPad = Path.Combine(vroegeDataMap, "gebruikers-modus.txt");
    var meerdereGebruikers = File.Exists(modusPad) && File.ReadAllText(modusPad).Trim().Equals("meerdere", StringComparison.OrdinalIgnoreCase);
    args = [.. args, "--urls", meerdereGebruikers ? "http://0.0.0.0:8100" : "http://127.0.0.1:8100"];
}
var builder = WebApplication.CreateSlimBuilder(args);
builder.Host.UseWindowsService(options => options.ServiceName = "NZBstreamer");
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, ServerJson.Default));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(1, PluginJson.Default));
builder.Services.AddOpenApi();

var data = builder.Configuration["Data"] ?? Path.Combine(AppContext.BaseDirectory, "data");
await new InstallatieWizard(Console.In, Console.Out).ProbeerInrichtingBestandAsync(data,
    builder.Configuration["inrichting"] ?? Environment.GetCommandLineArgs().SkipWhile(a => !a.Equals("--inrichting", StringComparison.OrdinalIgnoreCase)).Skip(1).FirstOrDefault());
builder.Services.AddSingleton(new InstellingenOpslag(data));
builder.Services.AddSingleton<ActieveStreams>();
builder.Services.AddSingleton(sp => new ServerUpdateBeheer(data,
    typeof(Program).Assembly.GetName().Version ?? new Version(0, 0)));
builder.Services.AddSingleton(sp => new ServerUpdateWorker(sp.GetRequiredService<InstellingenOpslag>(), sp.GetRequiredService<ServerUpdateBeheer>(),
    sp.GetRequiredService<ActieveStreams>(), sp.GetRequiredService<IHostApplicationLifetime>(), data, sp.GetRequiredService<ILogger<ServerUpdateWorker>>()));
builder.Services.AddHostedService(sp => sp.GetRequiredService<ServerUpdateWorker>());
builder.Services.AddSingleton(_ =>
{
    var opslag = new GebruikersOpslag(data);
    var naam = Environment.GetEnvironmentVariable("NZBSTREAMER_HERSTEL_NAAM");
    var wachtwoord = Environment.GetEnvironmentVariable("NZBSTREAMER_HERSTEL_WACHTWOORD");
    if (naam is not null || wachtwoord is not null)
    {
        Environment.SetEnvironmentVariable("NZBSTREAMER_HERSTEL_NAAM", null);
        Environment.SetEnvironmentVariable("NZBSTREAMER_HERSTEL_WACHTWOORD", null);
        if (naam is null || wachtwoord is null || !opslag.HerstelWachtwoord(naam, wachtwoord))
            throw new InvalidOperationException("Wachtwoordherstel is niet uitgevoerd; controleer de herstelnaam en een wachtwoord van minstens 10 tekens.");
    }
    return opslag;
});
builder.Services.AddSingleton<Verbindingen>();
builder.Services.AddSingleton(sp => new VerbruikOpslag(data));
builder.Services.AddSingleton(new MeldingenOpslag(data));
builder.Services.AddSingleton<IWensMeldingenVerzender,WensMeldingenVerzender>();
builder.Services.AddSingleton<NZBstreamer.Core.Nntp.IUsenetVerbruik>(sp => sp.GetRequiredService<VerbruikOpslag>());
builder.Services.AddHostedService<VerbruikFlusher>();
builder.Logging.Services.AddSingleton<ILoggerProvider>(sp => new PersistentLoggerProvider(sp.GetRequiredService<VerbruikOpslag>()));
builder.Services.AddSingleton(new NzbOpslag(data));
builder.Services.AddSingleton(sp => new StreamSessies(() => sp.GetRequiredService<Verbindingen>().Stream));
// Downloaden gebruikt de stream-pool (spots houden de sync-pool). Hulpprogramma's één keer zoeken.
var zevenZip = new Lazy<IUitpakker?>(ZevenZip.Zoek);
var par2 = new Lazy<IHersteller?>(Par2.Zoek);
var ffprobe = new Lazy<string?>(IngebouwdeOndertitels.ZoekProbe);
var ffmpegOndertitels = new Lazy<string?>(IngebouwdeOndertitels.ZoekFfmpeg);
builder.Services.AddSingleton(_ => new WachtwoordBoek(data));
builder.Services.AddSingleton(sp => new BekendeWachtwoorden(sp.GetRequiredService<WachtwoordBoek>(), sp.GetRequiredService<SpotIndex>(),
    () => sp.GetRequiredService<InstellingenOpslag>().LeesInstellingen().WachtwoordenOfStandaard));
builder.Services.AddSingleton(sp => new DownloadBeheer(data, () => sp.GetRequiredService<Verbindingen>().Stream, () => zevenZip.Value, () => par2.Value,
    werkte: (id, ww) => sp.GetRequiredService<BekendeWachtwoorden>().Werkte(id, ww), downloadMap: sp.GetRequiredService<InstellingenOpslag>().LeesInstellingen().DownloadMap));

builder.Services.AddSingleton(_ => new SpotIndex(data));      // via fabriek: DI ruimt hem op
builder.Services.AddSingleton<MeilisearchZoeker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MeilisearchZoeker>());
builder.Services.AddHostedService<SpotRetentieWorker>();
builder.Services.AddSingleton(sp => new AfbeeldingCache(Path.Combine(data, "afbeeldingen"), () => sp.GetRequiredService<Verbindingen>().Overzicht,
    () => sp.GetRequiredService<Verbindingen>().Sync, () => NZBstreamer.Core.Downloaden.Programma.Zoek(["ffmpeg"], [])));
builder.Services.AddSingleton(sp => new SpotSync(sp.GetRequiredService<SpotIndex>(), () => sp.GetRequiredService<Verbindingen>().Overzicht,
    periode: () => (true, sp.GetRequiredService<InstellingenOpslag>().LeesInstellingen().AchtergrondOfStandaard.PeriodeDagen)));
builder.Services.AddSingleton(sp => new SpotVoorlader(sp.GetRequiredService<SpotIndex>(), sp.GetRequiredService<AfbeeldingCache>(),
    () => sp.GetRequiredService<Verbindingen>().Overzicht, () => sp.GetRequiredService<Verbindingen>().Sync));

builder.Services.AddSingleton(sp => new NZBstreamer.Core.Metadata.Tmdb(data, () => sp.GetRequiredService<InstellingenOpslag>().LeesGeheimen().TmdbSleutel,
    () => sp.GetRequiredService<InstellingenOpslag>().LeesInstellingen().MetadataOfStandaard.Taal));
builder.Services.AddSingleton(sp => new MdbListRatings(data, () => sp.GetRequiredService<InstellingenOpslag>().LeesGeheimen().CijferSleutel));
builder.Services.AddSingleton<ISteamApi>(_ => new SteamApi(data));
builder.Services.AddSingleton(_ => new NZBstreamer.Core.Controle.Beschikbaarheid(data));
builder.Services.AddSingleton(sp =>
{
    var bib = new NZBstreamer.Core.Bibliotheek.StrmBibliotheek(data);
    var users = sp.GetRequiredService<GebruikersOpslag>();
    var beheerderId = new Lazy<long>(() => users.LijstGebruikers().First(u => u.Rol == "beheerder").Id);
    bib.StreamAdres = (basis, id) =>
    {
        if (!users.AccountsAan) return basis.TrimEnd('/') + "/api/stream/" + Uri.EscapeDataString(id);
        var token = users.VervangBibliotheekSleutel(beheerderId.Value, id).Sleutel;
        return basis.TrimEnd('/') + "/api/stream/" + Uri.EscapeDataString(id) + "?sleutel=" + Uri.EscapeDataString(token);
    };
    return bib;
});
builder.Services.AddSingleton(sp => new CentraleBlacklist(sp.GetRequiredService<SpotIndex>()));
builder.Services.AddSingleton(_ => new PluginInstellingen(data));
builder.Services.AddSingleton<VolledigeExport>(sp => new VolledigeExport(sp.GetRequiredService<InstellingenOpslag>(), sp.GetRequiredService<PluginInstellingen>(), sp.GetRequiredService<SpotIndex>()));
builder.Services.AddSingleton(sp => new PluginBeheer(data, () =>
{
    // Adres waarop plugins de kern bereiken: altijd via loopback.
    var a = sp.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()?.Addresses.FirstOrDefault() ?? "http://127.0.0.1:8100";
    return a.Replace("0.0.0.0", "127.0.0.1").Replace("[::]", "127.0.0.1").Replace("://+", "://127.0.0.1").Replace("://*", "://127.0.0.1");
}, (tekst, fout) => sp.GetRequiredService<ILogger<PluginBeheer>>().LogError(fout, "{PluginFout}", tekst)));
var app = builder.Build();
var accountsVereist = builder.Configuration.GetValue<bool>("AccountsVereist");
app.MapOpenApi("/api/openapi.json");
var startupUsers = app.Services.GetRequiredService<GebruikersOpslag>();
if (startupUsers.LeesInstelcodeVoorConsole() is { } installatiecode)
    app.Logger.LogWarning("Eerste inrichting open. Eenmalige installatiecode: {Installatiecode}", installatiecode);

bool PluginGebruikerPad(string path, string method)
{
    var delen = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (delen.Length < 3 || delen[0] != "api" || delen[1] != "plugin") return false;
    var manifest = PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins.FirstOrDefault(p => p.Id == delen[2]);
    if (manifest is null) return false;
    var gevraagd = "/" + string.Join('/', delen.Skip(3));
    return (manifest.GebruikersRoutes ?? []).Any(r => r.Methode.Equals(method, StringComparison.OrdinalIgnoreCase) && PastRoute(r.Pad, gevraagd));

    static bool PastRoute(string patroon, string pad)
    {
        var a = patroon.Split('/', StringSplitOptions.RemoveEmptyEntries); var b = pad.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return a.Length == b.Length && a.Zip(b).All(x => x.First.StartsWith('{') && x.First.EndsWith('}') ? x.Second.Length > 0 : x.First == x.Second);
    }
}

app.Use(async (ctx, next) =>
{
    var opslag = ctx.RequestServices.GetRequiredService<GebruikersOpslag>();
    if (!ctx.Request.Path.StartsWithSegments("/api")) { await next(); return; }
    var pad = ctx.Request.Path.Value ?? "";
    if (!opslag.AccountsAan)
    {
        // De desktopmodus heeft geen login: ook bij een per ongeluk ruimere bind alleen loopback toestaan.
        var host = ctx.Request.Host.Host;
        var hostIsLokaal = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(host.Trim('[', ']'), out var hostAdres) && IPAddress.IsLoopback(hostAdres);
        // Docker compose binds host-loopback only; inside its bridge the host request is a non-loopback peer.
        // Trust this only when explicitly enabled and the Host header is loopback.
        var loopbackProxyVertrouwd = hostIsLokaal && string.Equals(ctx.RequestServices.GetRequiredService<IConfiguration>()["TrustLoopbackProxy"], "true", StringComparison.OrdinalIgnoreCase);
        var installatieRoute = ctx.Request.Path == "/api/instellen/status" && HttpMethods.IsGet(ctx.Request.Method)
            || ctx.Request.Path == "/api/gebruikers/eerste" && HttpMethods.IsPost(ctx.Request.Method)
                && opslag.InstelcodeGeldig(ctx.Request.Headers["X-Installatiecode"].FirstOrDefault())
            || (ctx.Request.Path == "/api/instellen/import/voorbeeld" || ctx.Request.Path == "/api/instellen/import" || ctx.Request.Path == "/api/instellen/test-json/voorbeeld" || ctx.Request.Path == "/api/instellen/test-json")
                && HttpMethods.IsPost(ctx.Request.Method)
                && opslag.InstelcodeGeldig(ctx.Request.Headers["X-Installatiecode"].FirstOrDefault());
        if ((!GebruikersOpslag.IsLokaal(ctx.Connection.RemoteIpAddress) && !loopbackProxyVertrouwd || !hostIsLokaal) && !installatieRoute) { ctx.Response.StatusCode = 403; return; }
        if ((HttpMethods.IsPost(ctx.Request.Method) || HttpMethods.IsPut(ctx.Request.Method) || HttpMethods.IsDelete(ctx.Request.Method) || HttpMethods.IsPatch(ctx.Request.Method))
            && ctx.Request.Headers.Origin.Count > 0)
        {
            var origin = ctx.Request.Headers.Origin.ToString();
            var eigen = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
            if (!string.Equals(origin.TrimEnd('/'), eigen.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) { ctx.Response.StatusCode = 403; return; }
        }
        await next();
        return;
    }
    if ((HttpMethods.IsPost(ctx.Request.Method) || HttpMethods.IsPut(ctx.Request.Method) || HttpMethods.IsDelete(ctx.Request.Method) || HttpMethods.IsPatch(ctx.Request.Method))
        && ctx.Request.Headers.Origin.Count > 0)
    {
        var origin = ctx.Request.Headers.Origin.ToString();
        var eigen = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
        if (!string.Equals(origin.TrimEnd('/'), eigen.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) { ctx.Response.StatusCode = 403; return; }
    }
    if (pad == "/api/aanmelden/status" && HttpMethods.IsGet(ctx.Request.Method))
    {
        var statusSessie = opslag.VerifieerAanvraag(ctx.Request.Cookies[GebruikersOpslag.SessieCookie], null);
        if (statusSessie is not null) ctx.Items[GebruikersOpslag.ContextSleutel] = statusSessie;
        try { await next(); } finally { if (statusSessie?.SessieHash is not null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(statusSessie.SessieHash); }
        return;
    }
    if (pad == "/api/aanmelden" && HttpMethods.IsPost(ctx.Request.Method)
        || pad == "/api/gebruikers/eerste" && HttpMethods.IsPost(ctx.Request.Method)
        || pad.StartsWith("/api/kern/", StringComparison.Ordinal)) { await next(); return; }
    var sessie = opslag.VerifieerAanvraag(ctx.Request.Cookies[GebruikersOpslag.SessieCookie], ctx.Request.Headers.Authorization.FirstOrDefault()?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true ? ctx.Request.Headers.Authorization.ToString()[7..] : ctx.Request.Query["sleutel"].FirstOrDefault());
    if (sessie is null) { ctx.Response.StatusCode = 401; return; }
    ctx.Items[GebruikersOpslag.ContextSleutel] = sessie;
    try
    {
        var actiesRoute = pad == "/api/plugins/acties" || pad.StartsWith("/api/plugins/acties/", StringComparison.Ordinal);
        var pluginGebruikerRoute = PluginGebruikerPad(pad, ctx.Request.Method);
        var downloadOverzichtRoute = pad == "/api/download" && HttpMethods.IsGet(ctx.Request.Method);
        var gebruikerRoute = pad.StartsWith("/api/gebruikers", StringComparison.Ordinal) || pad.StartsWith("/api/plugins", StringComparison.Ordinal) && !actiesRoute && !pluginGebruikerRoute
            || pad.StartsWith("/api/instellingen", StringComparison.Ordinal) || pad.StartsWith("/api/wachtwoorden", StringComparison.Ordinal)
            || pad.StartsWith("/api/verbruik", StringComparison.Ordinal) || pad.StartsWith("/api/logboek", StringComparison.Ordinal)
            || pad.StartsWith("/api/spots/geblokkeerd", StringComparison.Ordinal) || pad == "/api/spots/sync" && !HttpMethods.IsGet(ctx.Request.Method)
            || pad.StartsWith("/api/plugin/", StringComparison.Ordinal) && !pluginGebruikerRoute;
        gebruikerRoute |= pad == "/api/bibliotheek/herstellen" || downloadOverzichtRoute;
        var eigenRoute = pad.StartsWith("/api/ik/", StringComparison.Ordinal) || pad.StartsWith("/api/sleutels", StringComparison.Ordinal) || pad.StartsWith("/api/meldingen", StringComparison.Ordinal);
        var gedeeld = pad.StartsWith("/api/spots", StringComparison.Ordinal) || pad.StartsWith("/api/nzb", StringComparison.Ordinal)
            || pad.StartsWith("/api/stream", StringComparison.Ordinal) || pad.StartsWith("/api/download", StringComparison.Ordinal)
            || pad.StartsWith("/api/bibliotheek", StringComparison.Ordinal) || pad.StartsWith("/api/sabnzbd", StringComparison.Ordinal)
            || pad.StartsWith("/api/beschikbaarheid", StringComparison.Ordinal);
        gedeeld |= actiesRoute || pluginGebruikerRoute;
        var streamId = pad.StartsWith("/api/stream/", StringComparison.Ordinal) ? Uri.UnescapeDataString(pad[12..].Split('/', StringSplitOptions.RemoveEmptyEntries)[0]) : null;
        if (sessie.IsApiSleutel && (streamId is null || sessie.Scope is null ||
            !(string.Equals(sessie.Scope, "bibliotheek:" + streamId, StringComparison.Ordinal) || sessie.Scope.StartsWith("bibliotheek:" + streamId + ":plugin:", StringComparison.Ordinal)))) { ctx.Response.StatusCode = 403; return; }
        if (sessie.Gebruiker.Rol != "beheerder" && (gebruikerRoute || !eigenRoute && !gedeeld)) { ctx.Response.StatusCode = 403; return; }
        await next();
    }
    finally { if (sessie.SessieHash is not null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(sessie.SessieHash); }
});

app.UseSwaggerUI(o =>
{
    o.RoutePrefix = "api/docs";
    o.SwaggerEndpoint("/api/openapi.json", "NZBstreamer API");
    o.DocumentTitle = "NZBstreamer API";
    o.IndexStream = () => new MemoryStream(System.Text.Encoding.UTF8.GetBytes("""
        <!doctype html><html lang="nl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>NZBstreamer API</title><link rel="stylesheet" href="./swagger-ui.css"></head><body><div id="swagger-ui"></div><script src="./swagger-ui-bundle.js"></script><script src="./swagger-ui-standalone-preset.js"></script><script>window.onload=()=>{window.ui=SwaggerUIBundle({url:"/api/openapi.json",dom_id:"#swagger-ui",deepLinking:true,presets:[SwaggerUIBundle.presets.apis,SwaggerUIStandalonePreset],plugins:[SwaggerUIBundle.plugins.DownloadUrl],layout:"StandaloneLayout",validatorUrl:null})}</script></body></html>
        """));
});

// Leg trage API-aanroepen vast zonder querystrings of streamverkeer in het logboek op te nemen.
app.Use(async (ctx, next) =>
{
    var pad = ctx.Request.Path.Value ?? "";
    if (!pad.StartsWith("/api/", StringComparison.Ordinal) || pad.StartsWith("/api/stream/", StringComparison.Ordinal))
    { await next(); return; }
    var klok = Stopwatch.StartNew();
    try { await next(); }
    finally
    {
        klok.Stop();
        if (klok.Elapsed >= TimeSpan.FromSeconds(1))
        {
            var route = (ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "onbekende route";
            ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Performance")
                .LogWarning("Trage API-aanroep: {Methode} {Route} gaf HTTP {Status} in {DuurMs} ms", ctx.Request.Method, route, ctx.Response.StatusCode, klok.ElapsedMilliseconds);
        }
    }
});

app.Use(async (ctx, next) =>
{
    var pad = ctx.Request.Path.Value ?? "";
    var delen = pad.Split('/', StringSplitOptions.RemoveEmptyEntries);
    var stream = ctx.Request.Path.StartsWithSegments("/api/stream")
        || delen.Length >= 4 && delen[0] == "api" && delen[1] == "download" && (delen[3] is "stream" or "zip");
    if (!stream) { await next(); return; }
    var bewaking = ctx.RequestServices.GetRequiredService<ActieveStreams>();
    if (!bewaking.ProbeerStarten())
    {
        ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        ctx.Response.Headers["Retry-After"] = "15";
        await ctx.Response.WriteAsync("NZBstreamer wordt bijgewerkt. Probeer het zo opnieuw.", ctx.RequestAborted);
        return;
    }
    try { await next(); }
    finally { bewaking.Stoppen(); }
});

app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? "";
    var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    string? soort = null; string? id = null;
    if (parts.Length >= 3 && parts[0] == "api" && parts[1] == "stream") { soort = "stream"; id = parts[2]; }
    else if (parts.Length >= 4 && parts[0] == "api" && parts[1] == "download" && (parts[3] is "stream" or "zip" || parts[3] == "bestanden" && parts.Length == 5)) { soort = "download"; id = parts[2]; }
    else if (parts.Length == 4 && parts[0] == "api" && parts[1] == "nzb" && parts[3] == "bestand") { soort = "nzb"; id = parts[2]; }
    if (soort is null || id is null) { await next(); return; }
    var verbruik = ctx.RequestServices.GetRequiredService<VerbruikOpslag>();
    var body = ctx.Response.Body;
    var teller = new TelResponseStream(body, aantal =>
    {
        if (ctx.Response.StatusCode is >= 200 and < 300) verbruik.BytesVerzonden(aantal);
    });
    ctx.Response.Body = teller;
    var begin = DateTimeOffset.Now.ToUnixTimeMilliseconds();
    using var flushStop = new CancellationTokenSource();
    var flush = Task.Run(async () =>
    {
        try { while (true) { await Task.Delay(TimeSpan.FromSeconds(2), flushStop.Token); Bewaar(); } }
        catch (OperationCanceledException) { }
    });
    void Bewaar()
    {
        var delta = teller.NeemNieuweBytes();
        if (ctx.Response.StatusCode is >= 200 and < 300 && delta > 0)
        {
            try
            {
                var index = ctx.RequestServices.GetRequiredService<SpotIndex>();
                var spot = index.SpotVanNzb(id);
                var title = spot is null ? "" : index.TitelVan(spot)?.Titel ?? "";
                var user = (ctx.Items[GebruikersOpslag.ContextSleutel] as GebruikerSessie)?.Gebruiker.Naam ?? "";
                var nu = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                verbruik.VoegToe(soort,id,title,user,delta,begin,nu);
            }
            catch (Exception) { }
        }
    }
    try { await next(); }
    finally
    {
        flushStop.Cancel(); await flush;
        ctx.Response.Body = body;
        Bewaar();
    }
});

app.MapGet("/api/verbruik/totalen", (string? per, VerbruikOpslag v) => Results.Ok(v.Totalen(per is "week" or "maand" ? per : "dag")));
app.MapGet("/api/verbruik/live", (HttpContext ctx, VerbruikOpslag v) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    return Results.Json(v.LeesLive(), ServerJson.Default.LiveVerbruik);
});
app.MapGet("/api/verbruik", (int? pagina, int? perPagina, VerbruikOpslag v) => Results.Ok(v.Pagina(Math.Clamp(pagina ?? 1,1,100000),Math.Clamp(perPagina ?? 50,1,200))));
app.MapGet("/api/logboek", (string? niveau,string? zoek,int? aantal,int? minuten,VerbruikOpslag v) => Results.Ok(v.Logs(niveau,zoek,Math.Clamp(aantal ?? 200,1,1000),minuten)));
app.MapGet("/api/logboek/bestand", (string? niveau,string? zoek,int? aantal,int? minuten,VerbruikOpslag v) => Results.Text(string.Join(Environment.NewLine,v.Logs(niveau,zoek,Math.Clamp(aantal ?? 1000,1,1000),minuten).Select(x=>$"{DateTimeOffset.FromUnixTimeMilliseconds(x.Tijd):O} [{x.Niveau}] {x.Bron}: {x.Tekst}")),"text/plain; charset=utf-8"));

long MeldingenGebruiker(HttpContext ctx, GebruikersOpslag users) => users.AccountsAan
    ? ((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id : 0;
app.MapGet("/api/meldingen", (HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag, int? pagina, int? perPagina, string? soort, bool? gelezen, string? zoek, DateTimeOffset? vanaf, DateTimeOffset? tot) =>
    opslag.Lees(MeldingenGebruiker(ctx, users), Math.Clamp(pagina ?? 1, 1, 100000), Math.Clamp(perPagina ?? 25, 1, 100), soort, gelezen, zoek, vanaf, tot));
app.MapPut("/api/meldingen/gelezen", (MeldingenWijziging w, HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag) => { opslag.Markeer(MeldingenGebruiker(ctx, users), w.Ids, w.Gelezen); return Results.NoContent(); });
app.MapPut("/api/meldingen/status", (MeldingenStatusWijziging w, HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag) => { opslag.Markeer(MeldingenGebruiker(ctx, users), w.Ids, w.Gelezen); return Results.NoContent(); });
app.MapPut("/api/meldingen/gelezen/alles", (HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag) => { opslag.Markeer(MeldingenGebruiker(ctx, users), null, true); return Results.NoContent(); });
app.MapDelete("/api/meldingen/gelezen", (HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag) => { opslag.WisGelezen(MeldingenGebruiker(ctx, users)); return Results.NoContent(); });
app.MapDelete("/api/meldingen/{id:long}", (long id, HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag) => opslag.Verwijder(MeldingenGebruiker(ctx, users), id) ? Results.NoContent() : Results.NotFound());
app.MapPost("/api/meldingen/test", (HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag) => Results.Ok(new { id = opslag.VoegToe(new MeldingAanmaken(MeldingenGebruiker(ctx, users), "test", "Testmelding", "Meldingen werken.", Ernst: "info")) }));
app.MapGet("/api/meldingen/stroom", async (HttpContext ctx, GebruikersOpslag users, MeldingenOpslag opslag, ServerUpdateBeheer updates) =>
{
    ctx.Response.ContentType = "text/event-stream"; ctx.Response.Headers.CacheControl = "no-cache";
    string? vorige = null; string? vorigeUpdate = null;
    try
    {
        while (!ctx.RequestAborted.IsCancellationRequested)
        {
            var pagina = opslag.Lees(MeldingenGebruiker(ctx, users), 1, 50, null, null, null);
            var json = JsonSerializer.Serialize(pagina, ServerJson.Default.MeldingenPagina);
            if (!string.Equals(json, vorige, StringComparison.Ordinal))
            { await ctx.Response.WriteAsync("event: meldingen\ndata: " + json + "\n\n", ctx.RequestAborted); await ctx.Response.Body.FlushAsync(ctx.RequestAborted); vorige = json; }
            var update = updates.Status;
            if (update.Fase == "herstart-binnenkort")
            {
                var updateJson = JsonSerializer.Serialize(update, ServerJson.Default.ServerUpdateStatus);
                if (!string.Equals(updateJson, vorigeUpdate, StringComparison.Ordinal))
                { await ctx.Response.WriteAsync("event: server-update\ndata: " + updateJson + "\n\n", ctx.RequestAborted); await ctx.Response.Body.FlushAsync(ctx.RequestAborted); vorigeUpdate = updateJson; }
            }
            await Task.Delay(TimeSpan.FromSeconds(15), ctx.RequestAborted);
        }
    }
    catch (OperationCanceledException) { }
});

app.MapGet("/api/aanmelden/status", (HttpContext ctx, GebruikersOpslag opslag) =>
{
    var g = ctx.Items[GebruikersOpslag.ContextSleutel] as GebruikerSessie;
    return new GebruikersStatus(opslag.AccountsAan, g is not null, g?.Gebruiker.Naam, g?.Gebruiker.Rol);
});
app.MapGet("/api/instellen/status", (GebruikersOpslag opslag, InstellingenOpslag instellingen) =>
{
    var pad = Path.Combine(data, "installatie-wizard-open");
    var legeInstallatie = !opslag.AccountsAan && (accountsVereist || !instellingen.HeeftBestaandeInstellingen);
    if (legeInstallatie && !File.Exists(pad)) File.WriteAllText(pad, "");
    return Results.Json(new InstallatieStatus(File.Exists(pad) || legeInstallatie,
        opslag.AccountsAan, opslag.LijstGebruikers().Count > 0, accountsVereist), ServerJson.Default.InstallatieStatus);
});
app.MapPost("/api/instellen/start", (HttpContext ctx) =>
{
    File.WriteAllText(Path.Combine(data, "installatie-wizard-open"), "");
    return Results.NoContent();
});
app.MapPost("/api/instellen/voltooien", (HttpContext ctx, GebruikersOpslag opslag, Verbindingen verbindingen, SpotSync sync) =>
{
    if (opslag.AccountsAan && (ctx.Items[GebruikersOpslag.ContextSleutel] as GebruikerSessie)?.Gebruiker.Rol != "beheerder") return Results.Forbid();
    try { File.Delete(Path.Combine(data, "installatie-wizard-open")); }
    catch (IOException) { return Results.Problem("De wizardstatus kon niet worden opgeslagen.", statusCode: 500); }
    if (verbindingen.Ingesteld) _ = Task.Run(async () => await sync.RondeAsync());
    return Results.NoContent();
});
app.MapPost("/api/aanmelden", (AanmeldVerzoek v, HttpContext ctx, GebruikersOpslag opslag) =>
{
    var r = opslag.Aanmelden(v.Naam, v.Wachtwoord, ctx.Connection.RemoteIpAddress);
    if (r.WachttijdSeconden is { } wachttijd) { ctx.Response.Headers.RetryAfter = wachttijd.ToString(); return Results.Json(new Melding("Te veel aanmeldpogingen."), ServerJson.Default.Melding, statusCode: 429); }
    if (r.Gebruiker is null || r.Token is null) return Results.Json(new Melding("Naam of wachtwoord is onjuist."), ServerJson.Default.Melding, statusCode: 401);
    ctx.Response.Cookies.Append(GebruikersOpslag.SessieCookie, r.Token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = ctx.Request.IsHttps, Path = "/", MaxAge = TimeSpan.FromDays(30) });
    return Results.Ok(new GebruikersStatus(true, true, r.Gebruiker.Naam, r.Gebruiker.Rol));
});
app.MapPut("/api/instellingen/modus", (AccountModusWijziging v, HttpContext ctx, GebruikersOpslag opslag, SpotIndex index, InstellingenOpslag instellingen) =>
{
    if (v.Modus == "een")
    {
        if (accountsVereist) return Results.BadRequest(new Melding("Deze installatie vereist gebruikersaccounts."));
        if (opslag.AccountsAan && v.Bevestiging != "EEN GEBRUIKER") return Results.BadRequest(new Melding("Typ EEN GEBRUIKER om accounts uit te schakelen."));
        opslag.SluitAlleSessies();
        try { opslag.ZetAccountsAan(false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Results.Problem("De gebruikersmodus kon niet worden opgeslagen.", statusCode: 500); }
        ctx.Response.Cookies.Delete(GebruikersOpslag.SessieCookie, new CookieOptions { Path = "/", SameSite = SameSiteMode.Strict, Secure = ctx.Request.IsHttps });
        return Results.Json(new GebruikersStatus(false, false, null, null), ServerJson.Default.GebruikersStatus);
    }
    if (v.Modus != "meerdere") return Results.BadRequest(new Melding("Kies één gebruiker of meerdere gebruikers."));
    if (opslag.AccountsAan) return Results.Ok(new GebruikersStatus(true, true, ((GebruikerSessie?)ctx.Items[GebruikersOpslag.ContextSleutel])?.Gebruiker.Naam, "beheerder"));

    AanmeldResultaat login;
    var bestaandeGebruikers = opslag.LijstGebruikers();
    if (bestaandeGebruikers.Count == 0)
    {
        var eerste = opslag.EersteGebruiker(v.Naam ?? "", v.Wachtwoord ?? "", ctx.Connection.RemoteIpAddress, v.Instelcode, index.Bewaard(), instellingen.LeesInstellingen().ReleaseOfStandaard);
        if (eerste.Gebruiker is null) return Results.BadRequest(new Melding(eerste.Fout ?? "Beheerdersaccount maken is mislukt."));
        login = opslag.Aanmelden(eerste.Gebruiker.Naam, v.Wachtwoord, ctx.Connection.RemoteIpAddress);
    }
    else login = opslag.Aanmelden(v.Naam, v.Wachtwoord, ctx.Connection.RemoteIpAddress);
    if (login.Gebruiker?.Rol != "beheerder" || login.Token is null)
    {
        if (login.Token is { } ongeldigToken && opslag.VerifieerAanvraag(ongeldigToken, null) is { } ongeldigSessie)
        { opslag.SluitSessie(ongeldigSessie.SessieHash); if (ongeldigSessie.SessieHash is not null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(ongeldigSessie.SessieHash); }
        return Results.Json(new Melding("Beheerdersnaam of wachtwoord is onjuist."), ServerJson.Default.Melding, statusCode: 401);
    }
    try { opslag.ZetAccountsAan(true); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Results.Problem("De gebruikersmodus kon niet worden opgeslagen.", statusCode: 500); }
    ctx.Response.Cookies.Append(GebruikersOpslag.SessieCookie, login.Token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = ctx.Request.IsHttps, Path = "/", MaxAge = TimeSpan.FromDays(30) });
    return Results.Ok(new GebruikersStatus(true, true, login.Gebruiker.Naam, login.Gebruiker.Rol));
});
app.MapDelete("/api/aanmelden", (HttpContext ctx, GebruikersOpslag opslag) =>
{
    var g = ctx.Items[GebruikersOpslag.ContextSleutel] as GebruikerSessie;
    opslag.SluitSessie(g?.SessieHash);
    ctx.Response.Cookies.Delete(GebruikersOpslag.SessieCookie, new CookieOptions { Path = "/", SameSite = SameSiteMode.Strict, Secure = ctx.Request.IsHttps });
    return Results.NoContent();
});
app.MapPost("/api/gebruikers/eerste", (EersteGebruikerVerzoek v, HttpContext ctx, GebruikersOpslag opslag, SpotIndex index, InstellingenOpslag instellingen) =>
{
    var code = ctx.Request.Headers["X-Installatiecode"].FirstOrDefault() ?? v.Instelcode;
    var r = opslag.EersteGebruiker(v.Naam ?? "", v.Wachtwoord ?? "", ctx.Connection.RemoteIpAddress, code, index.Bewaard(), instellingen.LeesInstellingen().ReleaseOfStandaard, v.Weergave);
    if (r.Gebruiker is null) return Results.BadRequest(new Melding(r.Fout ?? "Account aanmaken is mislukt."));
    return Results.Created("/api/aanmelden/status", new GebruikersStatus(true, false, null, null));
});
app.MapGet("/api/gebruikers", (GebruikersOpslag opslag) => opslag.LijstGebruikers());
app.MapPost("/api/gebruikers", (GebruikerAanmaak v, GebruikersOpslag opslag) =>
{
    var r = opslag.VoegToe(v.Naam, v.Wachtwoord, v.Rol);
    return r.Gebruiker is null ? Results.BadRequest(new Melding(r.Fout ?? "Gebruiker aanmaken is mislukt.")) : Results.Created($"/api/gebruikers/{r.Gebruiker.Id}", new GebruikerInfo(r.Gebruiker.Id, r.Gebruiker.Naam, r.Gebruiker.Rol));
});
app.MapPut("/api/gebruikers/{id:long}", (long id, GebruikerWijziging v, GebruikersOpslag opslag) =>
{
    var r = opslag.WijzigGebruiker(id, v);
    return r.Gebruiker is null ? Results.BadRequest(new Melding(r.Fout ?? "Gebruiker wijzigen is mislukt.")) : Results.Ok(new GebruikerInfo(r.Gebruiker.Id, r.Gebruiker.Naam, r.Gebruiker.Rol));
});
app.MapDelete("/api/gebruikers/{id:long}", async (long id, GebruikersOpslag opslag, MeldingenOpslag meldingen, PluginBeheer plugins) =>
{
    if (opslag.VerwijderGebruiker(id) is { } fout) return Results.Conflict(new Melding(fout));
    meldingen.WisGebruiker(id);
    await plugins.MeldGebeurtenisAsync("gebruiker-verwijderd", 1, gebruikerId: id);
    return Results.NoContent();
});
app.MapGet("/api/ik/instellingen", (HttpContext ctx, GebruikersOpslag opslag) => opslag.LeesVoorkeuren(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id));
app.MapPut("/api/ik/instellingen", (GebruikersVoorkeurenWijziging v, HttpContext ctx, GebruikersOpslag opslag) => { opslag.BewaarVoorkeuren(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id, v); return Results.NoContent(); });
app.MapGet("/api/ik/plugins", (HttpContext ctx, GebruikersOpslag users) =>
{
    if (ctx.Items[GebruikersOpslag.ContextSleutel] is not GebruikerSessie sessie) return Results.Unauthorized();
    var uid = sessie.Gebruiker.Id;
    var plugins = PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins
        .Where(p => p.GebruikersInstellingen is { Count: > 0 }).Select(p => PluginVoorkeurenVoorClient(p, uid, users)).ToArray();
    return Results.Ok(plugins);
});
app.MapPut("/api/ik/plugins/{id}/voorkeuren", (string id, PluginGebruikersVoorkeurWijziging wijziging, HttpContext ctx, GebruikersOpslag users) =>
{
    if (ctx.Items[GebruikersOpslag.ContextSleutel] is not GebruikerSessie sessie) return Results.Unauthorized();
    var manifest = Plugin(id);
    if (manifest?.GebruikersInstellingen is not { Count: > 0 } schema) return Results.NotFound();
    var regels = schema.ToDictionary(i => i.Sleutel, StringComparer.Ordinal);
    foreach (var (naam, waarde) in wijziging.Waarden)
    {
        if (!regels.TryGetValue(naam, out var regel)) return Results.BadRequest(new Melding($"Onbekende gebruikersinstelling: {naam}."));
        if (waarde.ValueKind != JsonValueKind.Null && NZBstreamer.Core.Plugins.PluginInstellingen.Fout(regel, waarde) is { } fout)
            return Results.BadRequest(new Melding($"{naam}: {fout}"));
    }
    var uid = sessie.Gebruiker.Id;
    var opgeslagen = users.LeesPluginVoorkeuren(uid, id);
    foreach (var (naam, waarde) in wijziging.Waarden)
    {
        if (waarde.ValueKind == JsonValueKind.Null) opgeslagen.Remove(naam);
        else opgeslagen[naam] = waarde;
    }
    users.BewaarPluginVoorkeuren(uid, id, opgeslagen);
    return Results.NoContent();
});
app.MapGet("/api/ik/plugins/{id}/voorkeuren", (string id, HttpContext ctx, GebruikersOpslag users) =>
{
    if (ctx.Items[GebruikersOpslag.ContextSleutel] is not GebruikerSessie sessie) return Results.Unauthorized();
    var manifest = Plugin(id);
    return manifest?.GebruikersInstellingen is { Count: > 0 } schema
        ? Results.Ok(PluginVoorkeurenVoorClient(manifest, sessie.Gebruiker.Id, users))
        : Results.NotFound();
});
app.MapGet("/api/ik/steam-sleutel", (HttpContext ctx, GebruikersOpslag users, InstellingenOpslag settings) =>
{
    var key = users.AccountsAan
        ? users.LeesSteamSleutel(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id)
        : settings.LeesGeheimen().SteamSleutel;
    return Results.Json(new SteamSleutelStatus(!string.IsNullOrWhiteSpace(key)), ServerJson.Default.SteamSleutelStatus);
});
app.MapPut("/api/ik/steam-sleutel", (SteamSleutelWijziging w, HttpContext ctx, GebruikersOpslag users, InstellingenOpslag settings) =>
{
    if (w.Sleutel is { Length: > 200 }) return Results.BadRequest(new Melding("Steam-sleutel is te lang."));
    if (users.AccountsAan)
        users.BewaarSteamSleutel(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id, w.Sleutel);
    else
    {
        var secrets = settings.LeesGeheimen();
        settings.Bewaar(settings.LeesInstellingen(), secrets with { SteamSleutel = string.IsNullOrWhiteSpace(w.Sleutel) ? null : w.Sleutel.Trim() });
    }
    return Results.NoContent();
});
app.MapGet("/api/ik/filters",(HttpContext ctx,GebruikersOpslag users)=>Results.Json(users.LeesFilterProfielen(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id),ServerJson.Default.FilterProfielen));
app.MapPut("/api/ik/filters",(FilterProfielen v,HttpContext ctx,GebruikersOpslag users)=>users.BewaarFilterProfielen(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id,v)?Results.NoContent():Results.BadRequest(new Melding("Filterprofielen ongeldig: maximaal 30 profielen met unieke ids en geldige filters.")));
app.MapPut("/api/ik/wachtwoord", (WachtwoordWijziging v, HttpContext ctx, GebruikersOpslag opslag) => opslag.WachtwoordWijzigen(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id, v.Oud, v.Nieuw) ? Results.NoContent() : Results.BadRequest(new Melding("Wachtwoord ongeldig of huidig wachtwoord onjuist.")));
app.MapGet("/api/sleutels", (HttpContext ctx, GebruikersOpslag opslag) => opslag.LijstSleutels(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id));
app.MapPost("/api/sleutels/stream/{id}", (string id, HttpContext ctx, GebruikersOpslag opslag) => Results.Ok(opslag.VervangBibliotheekSleutel(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id, id)));
app.MapDelete("/api/sleutels/{id}", (string id, HttpContext ctx, GebruikersOpslag opslag) => opslag.TrekSleutelIn(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id, id) ? Results.NoContent() : Results.NotFound());
app.MapPost("/api/bibliotheek/herstellen", (HttpContext ctx, GebruikersOpslag users, InstellingenOpslag settings, NZBstreamer.Core.Bibliotheek.StrmBibliotheek bib) =>
{
    var config = settings.LeesInstellingen().BibliotheekOfStandaard;
    if (!config.Ingesteld) return Results.Conflict(new Melding("Stel eerst de bibliotheekmap en het serveradres in."));
    var uid = ((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id;
    try
    {
        var aantal = bib.VernieuwStreamAdressen(config.Map!, id =>
        {
            var sleutel = users.VervangBibliotheekSleutel(uid, id).Sleutel;
            return config.BasisUrl!.TrimEnd('/') + "/api/stream/" + Uri.EscapeDataString(id) + "?sleutel=" + Uri.EscapeDataString(sleutel);
        });
        return Results.Ok(new BibliotheekHerstel(aantal));
    }
    catch (IOException e) { return Results.Problem("Kan de bibliotheekbestanden niet herschrijven: " + e.Message, statusCode: 500); }
    catch (UnauthorizedAccessException e) { return Results.Problem("Geen toegang tot de bibliotheekmap: " + e.Message, statusCode: 500); }
});

// Webclient meeleveren (4.3): staat er een map wwwroot naast de server (release/Docker), dan die serveren;
// onbekende niet-API-paden krijgen index.html (routes van de webclient). Tijdens ontwikkelen draait Vite apart.
var web = builder.Configuration["Web"] ?? Path.Combine(AppContext.BaseDirectory, "wwwroot");
if (File.Exists(Path.Combine(web, "index.html")))
{
    var bestanden = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(web);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = bestanden });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = bestanden });
    app.MapFallback(async ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = 404; return; }
        ctx.Response.ContentType = "text/html; charset=utf-8";
        await ctx.Response.SendFileAsync(bestanden.GetFileInfo("index.html"));
    });
}

// Spot-sync op de achtergrond: elke N minuten (instelling Achtergrond.SyncMinuten; 0 = alleen met de hand),
// daarna vooraf laden wat aanstaat. Configuratie "SpotSyncMinuten=0" zet de lus helemaal uit (tests).
if (builder.Configuration.GetValue("SpotSyncMinuten", 1) > 0)
    app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        var stop = app.Lifetime.ApplicationStopping;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stop);
            var sync = app.Services.GetRequiredService<SpotSync>();          // pas nu: database openen na het opstarten
            var voorlader = app.Services.GetRequiredService<SpotVoorlader>();
            var index = app.Services.GetRequiredService<SpotIndex>();
            var opslag = app.Services.GetRequiredService<InstellingenOpslag>();
            var verbindingen = app.Services.GetRequiredService<Verbindingen>();
            while (!stop.IsCancellationRequested)
            {
                var a = opslag.LeesInstellingen().AchtergrondOfStandaard;
                if (verbindingen.Ingesteld && a.SyncMinuten > 0)
                {
                    var voor = index.MaxId();
                    var nieuw = await sync.RondeAsync(stop);
                    if (nieuw > 0) _ = app.Services.GetRequiredService<PluginBeheer>().MeldGebeurtenisAsync("spots-nieuw", nieuw, stop);
                    try { await voorlader.RondeAsync(a, voor, stop); }
                    catch (Exception e) when (e is NntpFout or IOException) { }   // volgende ronde opnieuw
                    // Automatische bibliotheek (5.4): nieuwe films/afleveringen toevoegen, oude automatische weghalen.
                    var inst = opslag.LeesInstellingen();
                    if (inst.BibliotheekOfStandaard.Ingesteld)
                        try
                        {
                            var nzbs = app.Services.GetRequiredService<NzbOpslag>();
                            var tmdb = app.Services.GetRequiredService<NZBstreamer.Core.Metadata.Tmdb>();
                            await new NZBstreamer.Core.Bibliotheek.AutoBibliotheek(index, app.Services.GetRequiredService<NZBstreamer.Core.Bibliotheek.StrmBibliotheek>())
                                .RondeAsync(inst.BibliotheekOfStandaard, inst.ReleaseOfStandaard,
                                    async (mid, c) =>
                                    {
                                        try { var (u, id, _) = await SpotNzb.HaalAsync(voorlader, verbindingen.Sync, nzbs, index, mid, c); return u == SpotNzbUitslag.Ok ? id : null; }
                                        catch (Exception e) when (e is ArtikelNietGevonden or InvalidDataException or NzbFout) { return null; }
                                    },
                                    inst.MetadataOfStandaard.Aan && tmdb.Ingesteld
                                        ? async (titel, c) =>
                                        {
                                            try { return await tmdb.ZoekAsync(titel, c) is { } f ? (f.Titel, f.Jaar) : (null, null); }
                                            catch (Exception e) when (e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException) { return (null, null); }
                                        }
                                        : null,
                                    stop);
                        }
                        catch (Exception e) when (e is NntpFout or IOException or UnauthorizedAccessException) { }
                }
                await Task.Delay(TimeSpan.FromMinutes(Math.Max(1, a.SyncMinuten)), stop);
            }
        }
        catch (OperationCanceledException) { }
    }));

// Centrale blacklist: eens per dag vernieuwen als er een adres is ingesteld.
app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        var stop = app.Lifetime.ApplicationStopping;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stop);                         // laat de server eerst opstarten
            while (!stop.IsCancellationRequested)
            {
                var url = app.Services.GetRequiredService<InstellingenOpslag>().LeesInstellingen().BlacklistUrl;
                if (url.Length > 0 && app.Services.GetRequiredService<SpotIndex>().Zwartelijst() is var (_, bron, wanneer)
                    && (bron != url || wanneer is null || DateTimeOffset.UtcNow - wanneer > TimeSpan.FromHours(24)))
                    try { await app.Services.GetRequiredService<CentraleBlacklist>().BijwerkenAsync(url, stop); }
                    catch (BlacklistFout) { }                                          // oude lijst blijft; straks opnieuw
                await Task.Delay(TimeSpan.FromHours(24), stop);
            }
        }
        catch (OperationCanceledException) { }
    }));

// Usenet-controle (5.8): 's nachts (instelling Controle.Uur) elke opgeslagen NZB die aan de beurt is, één voor één.
if (builder.Configuration.GetValue("SpotSyncMinuten", 1) > 0)
    app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        var stop = app.Lifetime.ApplicationStopping;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(10), stop);
                var c = app.Services.GetRequiredService<InstellingenOpslag>().LeesInstellingen().ControleOfStandaard;
                var verbindingen = app.Services.GetRequiredService<Verbindingen>();
                if (!c.Aan || !verbindingen.Ingesteld || DateTime.Now.Hour != c.Uur) continue;
                var controle = app.Services.GetRequiredService<NZBstreamer.Core.Controle.Beschikbaarheid>();
                var nzbs = app.Services.GetRequiredService<NzbOpslag>();
                foreach (var id in nzbs.Ids().ToList())
                {
                    if (stop.IsCancellationRequested || DateTime.Now.Hour != c.Uur) break;      // binnen het uur blijven
                    if (!controle.IsAanDeBeurt(id, c.Dagen) || nzbs.Lees(id) is not { } nzb) continue;
                    try { await controle.ControleerAsync(id, nzb, verbindingen.Sync, stop, c.NachtGelijktijdigeControles); }
                    catch (Exception e) when (e is NntpFout or IOException) { break; }                   // morgen verder
                }
            }
        }
        catch (OperationCanceledException) { }
    }));

app.MapGet("/api/health", () => new Gezondheid("ok", typeof(Program).Assembly.GetName().Version?.ToString() ?? "0"));
app.MapGet("/api/plugins", () => PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins);
// Plugins starten (3.1) zodra de server luistert; "PluginsStarten=false" zet dat uit.
if (builder.Configuration.GetValue("PluginsStarten", true))
    app.Lifetime.ApplicationStarted.Register(() => app.Services.GetRequiredService<PluginBeheer>().StartAlles());
app.MapGet("/api/plugins/status", (PluginBeheer beheer) => beheer.Status());
app.MapGet("/api/onderhoud/wissen",(SpotIndex index,AfbeeldingCache afbeeldingen)=>Results.Json(new OnderhoudStatus(new(index.AantalSpots(),File.Exists(Path.Combine(data,"spots.db"))?new FileInfo(Path.Combine(data,"spots.db")).Length:0),afbeeldingen.Info()),ServerJson.Default.OnderhoudStatus));
app.MapPost("/api/onderhoud/wissen",async (OnderhoudWissenVerzoek v,SpotIndex index,AfbeeldingCache afbeeldingen,MeilisearchZoeker meilisearch,CancellationToken ct)=>
{
    if(v.Bevestiging!="WISSEN"||v.Onderdelen is null||v.Onderdelen.Count==0||v.Onderdelen.Any(x=>x is not("spots" or "afbeeldingen"))||v.Onderdelen.Distinct().Count()!=v.Onderdelen.Count)return Results.Json(new Melding("Kies onderdelen en typ WISSEN ter bevestiging."),ServerJson.Default.Melding,statusCode:400);
    try{if(v.Onderdelen.Contains("spots")){index.WisSpots();meilisearch.VraagHerindexering();}if(v.Onderdelen.Contains("afbeeldingen"))await afbeeldingen.WisAsync(ct);return Results.Json(new OnderhoudWissenAntwoord(v.Onderdelen,null),ServerJson.Default.OnderhoudWissenAntwoord);}
    catch(IOException){return Results.Json(new OnderhoudWissenAntwoord(v.Onderdelen,"Een of meer cachebestanden waren in gebruik; probeer opnieuw."),ServerJson.Default.OnderhoudWissenAntwoord,statusCode:500);}
});
app.MapPut("/api/plugins/{id}/status", async (string id, PluginStatusWijziging w, PluginBeheer beheer) =>
    await beheer.ZetIngeschakeldAsync(id, w.Ingeschakeld) ? Results.NoContent() : Results.NotFound());
// Pluginbeheer (5.12): ZIP installeren / up- of downgraden (instellingen blijven), verwijderen (?gegevens=true: ook de gegevens).
app.MapPost("/api/plugins", async (HttpContext ctx, PluginBeheer beheer, PluginInstellingen pluginInstellingen, InstellingenOpslag instellingen) =>
{
    if (ctx.Request.ContentLength > PluginPakket.MaxZip) return Results.BadRequest(new Melding("Het pakket is groter dan 200 MB."));
    if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } grens) grens.MaxRequestBodySize = PluginPakket.MaxZip + 1;
    try
    {
        var starten = app.Configuration.GetValue("PluginsStarten", true);
        var installatie = await beheer.InstalleerAsync(ctx.Request.Body, starten: false, ct: ctx.RequestAborted);
        if (installatie.Plugin.Id == "sabnzbd" && !pluginInstellingen.HeeftOpgeslagen("sabnzbd"))
        {
            var oud = instellingen.LeesInstellingen().SabnzbdOfStandaard;
            var sleutel = instellingen.LeesGeheimen().SabnzbdApiSleutel;
            if (oud.Ingesteld && !string.IsNullOrWhiteSpace(sleutel))
            {
                var json = JsonSerializer.SerializeToElement(new SabnzbdPluginInstellingen(oud.Url, sleutel, ""), ServerJson.Default.SabnzbdPluginInstellingen);
                pluginInstellingen.Bewaar(installatie.Plugin, json.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal));
            }
        }
        if (starten) beheer.Start(installatie.Plugin);
        return Results.Ok(installatie);
    }
    catch (PluginPakketFout e) { return Results.BadRequest(new Melding(e.Message)); }
});
// Versleutelde export/import van alle plugininstellingen (5.12); wachtwoord alleen in de body, nooit gelogd.
app.MapPost("/api/plugins/export", (PluginWachtwoord v, PluginInstellingen opslag) =>
    v.Wachtwoord is not { Length: >= 8 } ? Results.BadRequest(new Melding("Kies een wachtwoord van minstens 8 tekens."))
    : Results.File(opslag.Exporteer(v.Wachtwoord), "application/octet-stream", "nzbstreamer-plugins.nzbsp"));
app.MapPost("/api/plugins/import", (PluginImport v, PluginInstellingen opslag) =>
{
    byte[] bestand;
    try { bestand = Convert.FromBase64String(v.Bestand ?? ""); } catch (FormatException) { return Results.BadRequest(new Melding("Het bestand is niet goed meegestuurd.")); }
    try { return Results.Ok(opslag.Importeer(bestand, v.Wachtwoord ?? "")); }
    catch (PluginPakketFout e) { return Results.BadRequest(new Melding(e.Message)); }
});
// Alle instellingen in één versleuteld bestand; wachtwoord alleen in de body.
app.MapPost("/api/instellingen/export", (PluginWachtwoord v, VolledigeExport export, GebruikersOpslag users) =>
    v.Wachtwoord is not { Length: >= 8 } ? Results.BadRequest(new Melding("Kies een wachtwoord van minstens 8 tekens."))
    : Results.File(export.Exporteer(v.Wachtwoord, users.ExporteerAccounts()), "application/octet-stream", "nzbstreamer-instellingen.nzbs"));
app.MapPost("/api/instellingen/import", async (PluginImport v, VolledigeExport export, GebruikersOpslag users, StreamSessies sessies, Verbindingen verbindingen, CancellationToken ct) =>
{
    byte[] bestand;
    try { bestand = Convert.FromBase64String(v.Bestand ?? ""); } catch (FormatException) { return Results.BadRequest(new Melding("Het bestand is niet goed meegestuurd.")); }
    try { export.Controleer(bestand, v.Wachtwoord ?? "", accounts => { _ = users.ControleerAccountsImport(accounts); }); users.ImporteerAccounts(await export.ImporteerAsync(bestand, v.Wachtwoord ?? "", ct)); }
    catch (Exception e) when (e is ExportFout or PluginPakketFout or InvalidDataException or JsonException) { return Results.BadRequest(new Melding(e.Message)); }
    sessies.Leeg();
    await verbindingen.VernieuwAsync();
    return Results.NoContent();
});
app.MapPost("/api/instellen/import/voorbeeld", (PluginImport v, VolledigeExport export, PluginBeheer beheer) =>
{
    byte[] bestand;
    try { bestand = Convert.FromBase64String(v.Bestand ?? ""); } catch (FormatException) { return Results.BadRequest(new Melding("Het bestand is niet goed meegestuurd.")); }
    try
    {
        var geinstalleerd = beheer.Status().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        return Results.Json(export.Voorbeeld(bestand, v.Wachtwoord ?? "", geinstalleerd), ServerJson.Default.ExportImportVoorbeeld);
    }
    catch (Exception e) when (e is ExportFout or PluginPakketFout) { return Results.BadRequest(new Melding(e.Message)); }
});
app.MapPost("/api/instellen/import", async (PluginImport v, VolledigeExport export, PluginBeheer beheer, GebruikersOpslag users, StreamSessies sessies, Verbindingen verbindingen, CancellationToken ct) =>
{
    if (users.AccountsAan) return Results.Conflict(new Melding("Meld aan als beheerder om instellingen te importeren."));
    byte[] bestand;
    try { bestand = Convert.FromBase64String(v.Bestand ?? ""); } catch (FormatException) { return Results.BadRequest(new Melding("Het bestand is niet goed meegestuurd.")); }
    IReadOnlySet<string>? doelen = null;
    if (v.PluginDoelen is not null)
    {
        var bekend = beheer.Status().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        if (v.PluginDoelen.Any(id => !PluginPakket.GeldigId(id) || !bekend.Contains(id))) return Results.BadRequest(new Melding("Selecteer alleen plugins die al zijn geïnstalleerd."));
        doelen = v.PluginDoelen.ToHashSet(StringComparer.Ordinal);
    }
    byte[]? accounts;
    try { export.Controleer(bestand, v.Wachtwoord ?? "", accounts => { _ = users.ControleerAccountsImport(accounts); }); accounts = await export.ImporteerAsync(bestand, v.Wachtwoord ?? "", ct, doelen); }
    catch (Exception e) when (e is ExportFout or PluginPakketFout or InvalidDataException or JsonException) { return Results.BadRequest(new Melding(e.Message)); }
    if (accounts is not null) users.ImporteerAccounts(accounts);
    sessies.Leeg();
    await verbindingen.VernieuwAsync();
    try { File.Delete(Path.Combine(data, "installatie-wizard-open")); } catch (IOException) { }
    return Results.NoContent();
});
app.MapPost("/api/instellen/test-json/voorbeeld", (TestInrichtingImport v) =>
{
    byte[] bytes;
    try { bytes = Convert.FromBase64String(v.Bestand ?? ""); } catch (FormatException) { return Results.BadRequest(new Melding("Het bestand is niet goed meegestuurd.")); }
    var (voorbeeld, fout) = InrichtingTestBestand.VoorbeeldJson(bytes);
    return voorbeeld is null ? Results.BadRequest(new Melding(fout ?? "Het bestand is ongeldig.")) : Results.Json(voorbeeld, ServerJson.Default.TestInrichtingVoorbeeld);
});
app.MapPost("/api/instellen/test-json", async (HttpRequest request, GebruikersOpslag users, CancellationToken ct) =>
{
    if (users.AccountsAan) return Results.Conflict(new Melding("Meld aan als beheerder om instellingen te importeren."));
    if (!request.HasFormContentType) return Results.BadRequest(new Melding("Stuur test.json als formulierbestand mee."));
    var form = await request.ReadFormAsync(ct);
    var jsonFile = form.Files.GetFile("bestand");
    if (jsonFile is null || jsonFile.Length is 0 or > 1024 * 1024) return Results.BadRequest(new Melding("test.json ontbreekt of is groter dan 1 MB."));
    var total = 0L;
    var zips = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    foreach (var zip in form.Files.Where(f => f.Name == "plugins"))
    {
        var naam = Path.GetFileName(zip.FileName);
        if (naam != zip.FileName || !naam.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || zip.Length == 0 || zip.Length > 24 * 1024 * 1024 || !zips.TryAdd(naam, []))
            return Results.BadRequest(new Melding("Een plugin-ZIP heeft een ongeldige naam, grootte of is dubbel meegestuurd."));
        total += zip.Length;
        if (total > 24 * 1024 * 1024) return Results.BadRequest(new Melding("De plugin-ZIP's zijn samen groter dan 24 MB."));
        await using var memory = new MemoryStream();
        await zip.CopyToAsync(memory, ct);
        zips[naam] = memory.ToArray();
    }
    await using var jsonMemory = new MemoryStream();
    await jsonFile.CopyToAsync(jsonMemory, ct);
    var (gelukt, fout) = await InrichtingTestBestand.ImporteerJsonAsync(data, jsonMemory.ToArray(), zips);
    if (!gelukt) return Results.BadRequest(new Melding(fout ?? "Instellingen konden niet worden geïmporteerd."));
    try { File.Delete(Path.Combine(data, "installatie-wizard-open")); } catch (IOException) { }
    return Results.NoContent();
});
app.MapDelete("/api/plugins/{id}", async (string id, bool? gegevens, PluginBeheer beheer, PluginInstellingen opslag, GebruikersOpslag users) =>
{
    if (!await beheer.VerwijderAsync(id, gegevens == true)) return Results.NotFound();
    if (gegevens == true) opslag.Wis(id);
    users.TrekPluginBibliotheekSleutelsIn(id);
    return Results.NoContent();
});
// Kern-API voor plugins: alleen met het eigen token van de plugin (kop X-Plugin-Token).
app.MapGet("/api/kern/instellingen", (HttpRequest req, PluginBeheer beheer, PluginInstellingen opslag) =>
    beheer.VanToken(req.Headers["X-Plugin-Token"].FirstOrDefault()) is { } m ? Results.Ok(opslag.VoorPlugin(m)) : Results.Unauthorized());
PluginManifest? KernPlugin(HttpRequest req, PluginBeheer beheer) => beheer.VanToken(req.Headers["X-Plugin-Token"].FirstOrDefault());
app.MapPost("/api/kern/meldingen", async (HttpRequest req, PluginBeheer beheer, MeldingenOpslag opslag, IWensMeldingenVerzender verzender, CancellationToken ct) =>
{
    if (KernPlugin(req, beheer) is null) return Results.Unauthorized();
    var m = await req.ReadFromJsonAsync(ServerJson.Default.MeldingAanmaken, ct);
    if (m is null) return Results.BadRequest();
    var id = opslag.VoegToe(m);
    if (m.Soort is "wens" or "wens-aflevering")
    {
        await verzender.VerstuurAsync("email", m.Titel, m.Tekst, ct);
        await verzender.VerstuurAsync("telegram", m.Titel, m.Tekst, ct);
    }
    return Results.Ok(new { id });
});
app.MapGet("/api/kern/spots", (HttpRequest req, PluginBeheer beheer, SpotIndex index, string? tekst, string? categorie, string? groep, string? sinds, int? pagina, int? perPagina) =>
{
    if (KernPlugin(req, beheer) is null) return Results.Unauthorized();
    DateTimeOffset? vanaf = DateTimeOffset.TryParse(sinds, out var datum) ? datum : null;
    return Results.Ok(index.Zoek(new SpotZoekVraag(Tekst: tekst, Categorie: int.TryParse(categorie, out var c) ? c : null, Groep: groep, Pagina: pagina ?? 1, PerPagina: perPagina ?? 50, Gegroepeerd: groep is not null, Sinds: vanaf)));
});
app.MapGet("/api/kern/tmdb/zoeken", async (HttpRequest req, PluginBeheer beheer, InstellingenOpslag settings, NZBstreamer.Core.Metadata.Tmdb tmdb, CancellationToken ct) =>
{
    if (KernPlugin(req, beheer) is null) return Results.Unauthorized();
    var tekst=req.Query["tekst"].FirstOrDefault(); var soort=req.Query["soort"].FirstOrDefault();
    if(string.IsNullOrWhiteSpace(tekst))return Results.BadRequest(new Melding("Zoektekst ontbreekt."));
    if (!settings.LeesInstellingen().MetadataOfStandaard.Aan || !tmdb.Ingesteld) return Results.Conflict(new Melding("Stel Posters en een TMDB-sleutel in."));
    try { return Results.Json(await tmdb.ZoekLijstAsync(tekst, soort, ct), ServerJson.Default.IReadOnlyListTmdbTreffer); }
    catch (NZBstreamer.Core.Metadata.TmdbFout e) { return Results.Json(new Melding("TMDB zoeken is niet beschikbaar."), ServerJson.Default.Melding, statusCode: e.Status == System.Net.HttpStatusCode.Unauthorized ? 409 : 502); }
    catch (HttpRequestException) { return Results.Json(new Melding("TMDB zoeken is niet beschikbaar."), ServerJson.Default.Melding, statusCode: 502); }
    catch (ArgumentException) { return Results.BadRequest(new Melding("Ongeldige zoeksoort.")); }
});
app.MapGet("/api/kern/tmdb/{soort}/{id:long}", async (string soort,long id,HttpRequest req,PluginBeheer beheer,InstellingenOpslag settings,
    NZBstreamer.Core.Metadata.Tmdb tmdb,MdbListRatings ratings,CancellationToken ct) =>
{
    if(KernPlugin(req,beheer) is null)return Results.Unauthorized();
    if(soort is not("film" or "serie")||id<=0)return Results.BadRequest(new Melding("Ongeldig TMDB-id of soort."));
    if(!settings.LeesInstellingen().MetadataOfStandaard.Aan||!tmdb.Ingesteld)return Results.Conflict(new Melding("Stel Posters en een TMDB-sleutel in."));
    try
    {
        var info=await tmdb.TitelAsync(soort,id,ct);
        if(info is null)return Results.NotFound(new Melding("Titel niet gevonden."));
        var cijfer=await ratings.LeesAsync(soort,id,ct);
        return Results.Json(info with { Cijfers=cijfer },ServerJson.Default.TmdbTitelGegevens);
    }
    catch(NZBstreamer.Core.Metadata.TmdbFout e) when(e.Status==HttpStatusCode.NotFound){return Results.NotFound(new Melding("Titel niet gevonden."));}
    catch(NZBstreamer.Core.Metadata.TmdbFout e) when(e.Status==HttpStatusCode.Unauthorized){return Results.Conflict(new Melding("TMDB-sleutel ontbreekt of is ongeldig."));}
    catch(Exception e) when(e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
    { return Results.Json(new Melding("TMDB is niet bereikbaar."),ServerJson.Default.Melding,statusCode:502); }
});
app.MapGet("/api/kern/tmdb/bioscoop", async (long? tmdb,HttpRequest req,PluginBeheer beheer,InstellingenOpslag settings,NZBstreamer.Core.Metadata.Tmdb metadata,CancellationToken ct) =>
{
    if(KernPlugin(req,beheer) is null)return Results.Unauthorized();
    if(tmdb is <=0)return Results.BadRequest(new Melding("Ongeldig TMDB-id."));
    if(!settings.LeesInstellingen().MetadataOfStandaard.Aan||!metadata.Ingesteld)return Results.Conflict(new Melding("TMDB is niet ingesteld."));
    try{return Results.Json(await metadata.BioscoopTrailersAsync(tmdb,ct),ServerJson.Default.IReadOnlyListBioscoopTrailer);}
    catch(Exception e) when(e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException)
    {return Results.Json(new Melding("Bioscooptrailers zijn niet beschikbaar."),ServerJson.Default.Melding,statusCode:502);}
});
app.MapGet("/api/kern/spots/beste", (HttpRequest req, PluginBeheer beheer, SpotIndex index, string? groep, InstellingenOpslag instellingen) =>
    KernPlugin(req, beheer) is null ? Results.Unauthorized() : string.IsNullOrEmpty(groep) ? Results.BadRequest() : ReleaseKeuze.Kies(index.Zoek(new SpotZoekVraag(Groep: groep, PerPagina: 200)).Spots, instellingen.LeesInstellingen().ReleaseOfStandaard) is { } beste ? Results.Ok(beste) : Results.NotFound());
app.MapGet("/api/kern/spots/{messageId}", async (string messageId, HttpRequest req, PluginBeheer beheer, Verbindingen verbindingen, SpotVoorlader voorlader, CancellationToken ct) =>
    KernPlugin(req, beheer) is null ? Results.Unauthorized() : !verbindingen.Ingesteld ? Results.StatusCode(503) : await voorlader.DetailAsync(messageId, ct) is { } detail ? Results.Ok(detail) : Results.NotFound());
app.MapGet("/api/kern/spots/{messageId}/metadata", async (string messageId, HttpRequest req, PluginBeheer beheer, SpotIndex index, InstellingenOpslag settings, NZBstreamer.Core.Metadata.Tmdb tmdb, CancellationToken ct) =>
{
    if (KernPlugin(req, beheer) is null) return Results.Unauthorized();
    if (!settings.LeesInstellingen().MetadataOfStandaard.Aan || !tmdb.Ingesteld) return Results.StatusCode(503);
    if (index.TitelVan(messageId) is not { Categorie: 0 } spot) return Results.NotFound();
    try { return Results.Json(await tmdb.ZoekAsync(spot.Titel, ct), ServerJson.Default.FilmInfo); }
    catch (Exception e) when (e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException) { return Results.Json(new Melding("Metadata niet beschikbaar."), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapPost("/api/kern/spots/{messageId}/nzb", async (string messageId, HttpRequest req, PluginBeheer beheer, Verbindingen verbindingen, NzbOpslag nzbs, SpotVoorlader voorlader, SpotIndex index, CancellationToken ct) =>
{
    if (KernPlugin(req, beheer) is null) return Results.Unauthorized();
    if (!verbindingen.Ingesteld) return Results.StatusCode(503);
    try { var (u, id, n) = await SpotNzb.HaalAsync(voorlader, verbindingen.Sync, nzbs, index, messageId, ct); return u == SpotNzbUitslag.Ok ? Results.Ok(new KernNzb(id!, NzbOpslag.KiesVideo(n!)?.Bestandsnaam ?? n!.Bestanden.First().Bestandsnaam)) : Results.NotFound(); }
    catch (Exception e) when (e is NntpFout or ArtikelNietGevonden or InvalidDataException or NzbFout) { return Results.NotFound(); }
});
app.MapGet("/api/kern/nzb/{id}/bestand", (string id, HttpRequest req, PluginBeheer beheer, NzbOpslag nzbs) => KernPlugin(req, beheer) is null ? Results.Unauthorized() : nzbs.LeesBytes(id) is { } bytes ? Results.File(bytes, "application/x-nzb", id + ".nzb") : Results.NotFound());
app.MapGet("/api/kern/nzb/{id}/inhoud", async (string id,HttpRequest req,PluginBeheer beheer,NzbOpslag nzbs,Verbindingen verbindingen,StreamSessies sessies,SpotVoorlader spots,BekendeWachtwoorden bekend,CancellationToken ct) =>
{
    if(KernPlugin(req,beheer) is null)return Results.Unauthorized();
    if(nzbs.Lees(id) is not { } nzb)return Results.NotFound();
    if(!verbindingen.Ingesteld)return Results.StatusCode(503);
    try{return Results.Ok(new ArchiefInhoud(await sessies.InhoudAsync(nzb,null,ct,spots.WachtwoordTekst(id),bekend.Voor(id),bekend.Max)));}
    catch(Exception e) when(e is GeenVideo or NotSupportedException or RarWachtwoordNodig){return Results.Conflict(new Melding(e.Message));}
    catch(Exception e) when(e is NntpFout or IOException or InvalidDataException){return Results.Json(new Melding("Archiefinhoud kon niet worden gelezen."),ServerJson.Default.Melding,statusCode:502);}
});
app.MapGet("/api/kern/bibliotheek", (HttpRequest req, PluginBeheer beheer, NZBstreamer.Core.Bibliotheek.StrmBibliotheek bib) =>
    KernPlugin(req, beheer) is null ? Results.Unauthorized() : Results.Json(bib.Lijst(), ServerJson.Default.ListBibliotheekItem));
app.MapPost("/api/kern/nzb/{id}/streamadres", (string id, HttpRequest req, PluginBeheer beheer, PluginInstellingen pluginInstellingen, NzbOpslag nzbs, GebruikersOpslag users, InstellingenOpslag settings) =>
{
    if (KernPlugin(req, beheer) is not { } plugin) return Results.Unauthorized();
    if (nzbs.Lees(id) is null) return Results.NotFound();
    var beheerder = users.LijstGebruikers().FirstOrDefault(u => u.Rol == "beheerder");
    var sleutel = users.AccountsAan && beheerder is not null ? users.NieuweApiSleutel(beheerder.Id, plugin.Naam, $"bibliotheek:{id}:plugin:{plugin.Id}").Sleutel : null;
    var pluginWaarden=pluginInstellingen.VoorPlugin(plugin);
    var root=pluginWaarden.TryGetValue("serverAdres",out var serverAdres)&&serverAdres.ValueKind==JsonValueKind.String?serverAdres.GetString()?.TrimEnd('/'):
        settings.LeesInstellingen().BibliotheekOfStandaard.BasisUrl?.TrimEnd('/') ?? $"{req.Scheme}://{req.Host}";
    var basis = root + $"/api/stream/{Uri.EscapeDataString(id)}";
    return Results.Ok(new KernStreamAdres(sleutel is null ? basis : basis + "?sleutel=" + Uri.EscapeDataString(sleutel)));
});
app.MapDelete("/api/kern/nzb/{id}/streamadres", (string id, HttpRequest req, PluginBeheer beheer, GebruikersOpslag users) =>
{
    if (KernPlugin(req, beheer) is not { } plugin) return Results.Unauthorized();
    var admin = users.LijstGebruikers().FirstOrDefault(u => u.Rol == "beheerder");
    if (admin is not null) users.TrekPluginBibliotheekSleutelIn(admin.Id,id,plugin.Id);
    return Results.NoContent();
});
// Plugins kunnen een eigen download starten en alleen de bestanden van die NZB zien.
app.MapPost("/api/kern/download/{id}",(string id,bool? alles,HttpRequest req,PluginBeheer beheer,NzbOpslag nzbs,Verbindingen verbindingen,DownloadBeheer downloads,SpotVoorlader spots,BekendeWachtwoorden bekend,CancellationToken ct)=>
{
    if(KernPlugin(req,beheer) is null)return Results.Unauthorized();
    if(nzbs.Lees(id) is not { } nzb)return Results.NotFound();
    if(!verbindingen.Ingesteld)return Results.StatusCode(503);
    var status=downloads.Start(id,nzb,WachtwoordKandidaten.MaakTot(bekend.Max,[StreamSessies.WachtwoordUit(nzb),..bekend.Voor(id)]),alles==true);
    return Results.Json(status,ServerJson.Default.DownloadStatus,statusCode:202);
});
app.MapGet("/api/kern/download/{id}",(string id,HttpRequest req,PluginBeheer beheer,DownloadBeheer downloads)=>KernPlugin(req,beheer) is null?Results.Unauthorized():NzbOpslag.GeldigId(id)&&downloads.Status(id) is { } status?Results.Json(status,ServerJson.Default.DownloadStatus):Results.NotFound());
app.MapGet("/api/kern/download/{id}/bestanden",(string id,HttpRequest req,PluginBeheer beheer,DownloadBeheer downloads)=>KernPlugin(req,beheer) is null?Results.Unauthorized():NzbOpslag.GeldigId(id)?Results.Json(downloads.Bestanden(id),ServerJson.Default.ListDownloadBestand):Results.NotFound());
app.MapGet("/api/kern/download/{id}/bestand/{nr:int}",(string id,int nr,HttpRequest req,PluginBeheer beheer,DownloadBeheer downloads)=>
{
    if(KernPlugin(req,beheer) is null)return Results.Unauthorized();
    if(!NzbOpslag.GeldigId(id)||downloads.BestandPad(id,nr) is not { } pad)return Results.NotFound();
    return Results.File(pad,"application/octet-stream",Path.GetFileName(pad),enableRangeProcessing:true);
});
// Doorsturen naar de plugin: /api/plugin/<id>/<pad> → http://127.0.0.1:<poort>/<pad>. Alleen het nodige meesturen.
var pluginHttp = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromMinutes(10) };
app.Map("/api/plugin/{id}/{**pad}", async (string id, string? pad, HttpContext ctx, PluginBeheer beheer) =>
{
    if (beheer.Adres(id) is not { } basis) { ctx.Response.StatusCode = 503; return; }
    using var vraag = new HttpRequestMessage(new HttpMethod(ctx.Request.Method), new Uri(basis, (pad ?? "") + ctx.Request.QueryString));
    if (ctx.Request.ContentLength > 0 || ctx.Request.Headers.TransferEncoding.Count > 0)
    {
        vraag.Content = new StreamContent(ctx.Request.Body);
        if (ctx.Request.ContentType is { } ct) vraag.Content.Headers.TryAddWithoutValidation("Content-Type", ct);
    }
    foreach (var k in new[] { "Accept", "Accept-Language", "Range" })
        if (ctx.Request.Headers.TryGetValue(k, out var w)) vraag.Headers.TryAddWithoutValidation(k, (IEnumerable<string>)w!);
    if (PluginGebruikerPad(ctx.Request.Path, ctx.Request.Method))
    {
        var user = ctx.Items[GebruikersOpslag.ContextSleutel] as GebruikerSessie;
        var users = ctx.RequestServices.GetRequiredService<GebruikersOpslag>();
        vraag.Headers.TryAddWithoutValidation("X-NZB-Gebruiker-Id", (users.AccountsAan ? user?.Gebruiker.Id : 0)?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0");
    }
    using var antwoord = await pluginHttp.SendAsync(vraag, HttpCompletionOption.ResponseHeadersRead, ctx.RequestAborted);
    ctx.Response.StatusCode = (int)antwoord.StatusCode;
    foreach (var (k, w) in antwoord.Content.Headers) if (k is "Content-Type" or "Content-Length" or "Content-Range" or "Content-Disposition") ctx.Response.Headers[k] = w.ToArray();
    foreach (var (k, w) in antwoord.Headers) if (k is "Accept-Ranges" or "Cache-Control") ctx.Response.Headers[k] = w.ToArray();
    await antwoord.Content.CopyToAsync(ctx.Response.Body, ctx.RequestAborted);
});
// Plugininstellingen (3.1): formulier volgens het schema in plugin.json; geheimen nooit terug naar de client.
PluginManifest? Plugin(string id) => PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins.FirstOrDefault(p => p.Id == id);
PluginGebruikersVoorkeuren PluginVoorkeurenVoorClient(PluginManifest p, long gebruikerId, GebruikersOpslag users)
{
    var schema = p.GebruikersInstellingen ?? [];
    var toegestane = schema.Select(i => i.Sleutel).ToHashSet(StringComparer.Ordinal);
    var waarden = users.LeesPluginVoorkeuren(gebruikerId, p.Id).Where(x => toegestane.Contains(x.Key)
        && schema.First(i => i.Sleutel == x.Key) is { } instelling
        && NZBstreamer.Core.Plugins.PluginInstellingen.Fout(instelling, x.Value) is null)
        .ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
    foreach (var instelling in schema)
        if (!waarden.ContainsKey(instelling.Sleutel) && instelling.Standaard is { } standaard) waarden[instelling.Sleutel] = standaard;
    return new PluginGebruikersVoorkeuren(p.Id, p.Naam, p.GebruikersInstellingen ?? [], waarden);
}
app.MapGet("/api/plugins/acties", (PluginBeheer beheer, HttpContext ctx, GebruikersOpslag users) => beheer.Draaiende().SelectMany(x => (x.Manifest.Acties ?? []).Where(a => !users.AccountsAan || a.Rol == "gebruiker" || ((GebruikerSessie?)ctx.Items[GebruikersOpslag.ContextSleutel])?.Gebruiker.Rol == "beheerder").Select(a => new PluginActieClient(x.Manifest.Id, a.Id, a.Label, a.Icoon, a.Bij, a.Categorieen, a.Rol))).ToList());
app.MapPost("/api/plugins/acties/{plugin}/{actie}", async (string plugin, string actie, ActieVerzoek v, HttpContext ctx, PluginBeheer beheer, GebruikersOpslag users, CancellationToken ct) =>
{
    var m = Plugin(plugin);
    var spec = m?.Acties?.FirstOrDefault(a => a.Id == actie);
    if (spec is null || beheer.Adres(plugin) is not { } adres) return Results.NotFound();
    if (users.AccountsAan && spec.Rol == "beheerder" && ((GebruikerSessie?)ctx.Items[GebruikersOpslag.ContextSleutel])?.Gebruiker.Rol != "beheerder") return Results.StatusCode(403);
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(5));
    try { using var antwoord = await pluginHttp.PostAsJsonAsync(new Uri(adres, "actie/" + Uri.EscapeDataString(actie)), v, ServerJson.Default.ActieVerzoek, timeout.Token); var body = await antwoord.Content.ReadFromJsonAsync(ServerJson.Default.ActieAntwoord, ct); return Results.Json(body ?? new ActieAntwoord("Plugin gaf geen antwoord."), ServerJson.Default.ActieAntwoord, statusCode: (int)antwoord.StatusCode); }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return Results.Json(new ActieAntwoord("Plugin is niet bereikbaar."), ServerJson.Default.ActieAntwoord, statusCode: 502); }
});
app.MapGet("/api/plugins/{id}/instellingen", (string id, PluginInstellingen opslag) =>
    Plugin(id) is { } m ? Results.Ok(opslag.VoorClient(m)) : Results.NotFound());
app.MapPut("/api/plugins/{id}/instellingen", (string id, Dictionary<string, JsonElement> invoer, PluginInstellingen opslag) =>
{
    if (Plugin(id) is not { } m) return Results.NotFound();
    var fouten = opslag.Bewaar(m, invoer);
    return fouten.Count > 0 ? Results.BadRequest(new Fouten(fouten)) : Results.NoContent();
});

// Releasekeuze (5.1): voorkeuren en de beste versie van een groep.
app.MapGet("/api/instellingen/wensen-meldingen", (InstellingenOpslag opslag) =>
{
    var i = opslag.LeesInstellingen().WensMeldingenOfStandaard; var g = opslag.LeesGeheimen();
    return Results.Ok(new WensMeldingenClient(new(i.EmailAan, i.Host, i.Poort, i.Gebruiker, i.Afzender, i.Geadresseerde, i.Tls, !string.IsNullOrEmpty(g.SmtpWachtwoord)), new(i.TelegramAan, !string.IsNullOrEmpty(g.TelegramBotToken), !string.IsNullOrEmpty(g.TelegramChatId))));
});
app.MapPut("/api/instellingen/wensen-meldingen", (WensMeldingenWijziging w, InstellingenOpslag opslag) =>
{
    if (w.Email.Poort is < 1 or > 65535 || w.Email.Host is null || w.Email.Host.Length > 255 || w.Email.Gebruiker?.Length > 255 || w.Email.Afzender?.Length > 320 || w.Email.Geadresseerde?.Length > 320 || w.SmtpWachtwoord?.Length > 4096 || w.TelegramBotToken?.Length > 512 || w.TelegramChatId?.Length > 128)
        return Results.BadRequest(new Melding("Een of meer meldingsinstellingen zijn ongeldig."));
    if (w.Email.Aan && (string.IsNullOrWhiteSpace(w.Email.Host) || !System.Net.Mail.MailAddress.TryCreate(w.Email.Afzender, out _) || !System.Net.Mail.MailAddress.TryCreate(w.Email.Geadresseerde, out _)))
        return Results.BadRequest(new Melding("Voor e-mail zijn host, afzender en ontvanger nodig."));
    var oud = opslag.LeesGeheimen();
    var nieuw = oud with { SmtpWachtwoord = w.WisSmtpWachtwoord ? null : string.IsNullOrEmpty(w.SmtpWachtwoord) ? oud.SmtpWachtwoord : w.SmtpWachtwoord,
        TelegramBotToken = w.WisTelegramGegevens ? null : string.IsNullOrEmpty(w.TelegramBotToken) ? oud.TelegramBotToken : w.TelegramBotToken,
        TelegramChatId = w.WisTelegramGegevens ? null : string.IsNullOrEmpty(w.TelegramChatId) ? oud.TelegramChatId : w.TelegramChatId };
    if (w.Telegram.Aan && (string.IsNullOrEmpty(nieuw.TelegramBotToken) || string.IsNullOrEmpty(nieuw.TelegramChatId))) return Results.BadRequest(new Melding("Voor Telegram zijn bot-token en chat-id nodig."));
    opslag.Bewaar(opslag.LeesInstellingen() with { WensMeldingen = new WensMeldingenInstellingen(w.Email.Aan, w.Email.Host, w.Email.Poort, w.Email.Gebruiker, w.Email.Afzender, w.Email.Geadresseerde, w.Email.Tls, w.Telegram.Aan) }, nieuw);
    return Results.NoContent();
});
app.MapPost("/api/instellingen/wensen-meldingen/test", async (WensMeldingTest v, InstellingenOpslag opslag, IWensMeldingenVerzender verzender, CancellationToken ct) =>
{
    if (v.Kanaal is not ("email" or "telegram")) return Results.BadRequest(new Melding("Kies email of telegram."));
    var i = opslag.LeesInstellingen().WensMeldingenOfStandaard; var g = opslag.LeesGeheimen();
    if (v.Kanaal == "email" && (!i.EmailAan || string.IsNullOrEmpty(i.Afzender) || string.IsNullOrEmpty(i.Geadresseerde))) return Results.Conflict(new Melding("E-mail is uit of niet volledig ingesteld."));
    if (v.Kanaal == "telegram" && (!i.TelegramAan || string.IsNullOrEmpty(g.TelegramBotToken) || string.IsNullOrEmpty(g.TelegramChatId))) return Results.Conflict(new Melding("Telegram is uit of niet volledig ingesteld."));
    return await verzender.VerstuurAsync(v.Kanaal, "NZBstreamer testmelding", "De meldingsverbinding werkt.", ct) ? Results.Ok(new Melding("Testmelding verzonden.")) : Results.Json(new Melding("Testmelding kon niet worden verzonden."), ServerJson.Default.Melding, statusCode: 502);
});
app.MapGet("/api/instellingen/release", (InstellingenOpslag opslag) => opslag.LeesInstellingen().ReleaseOfStandaard);
app.MapPut("/api/instellingen/release", (ReleaseVoorkeur r, InstellingenOpslag opslag) =>
{
    var fouten = new Dictionary<string, string>();
    if (r.MaxResolutie is not (480 or 576 or 720 or 1080 or 2160)) fouten["maxResolutie"] = "Kies 480, 576, 720, 1080 of 2160.";
    if (r.Codec is not (null or "H.264" or "H.265" or "AV1")) fouten["codec"] = "Kies H.264, H.265, AV1 of geen voorkeur.";
    if (r.MaxGrootteGb is < 1 or > 1000) fouten["maxGrootteGb"] = "Kies 1 tot 1000 GB, of leeg voor geen grens.";
    if (fouten.Count > 0) return Results.BadRequest(new Fouten(fouten));
    opslag.Bewaar(opslag.LeesInstellingen() with { Release = r }, opslag.LeesGeheimen());
    return Results.NoContent();
});
// Centrale blacklist: adres instellen (leeg = uit, lijst gewist) en nu bijwerken.
BlacklistDto Blacklist(InstellingenOpslag opslag, SpotIndex index)
{
    var (aantal, _, wanneer) = index.Zwartelijst();
    return new(opslag.LeesInstellingen().BlacklistUrl, aantal, wanneer);
}
app.MapGet("/api/instellingen/blacklist", (InstellingenOpslag opslag, SpotIndex index) => Blacklist(opslag, index));
app.MapPut("/api/instellingen/blacklist", async (BlacklistWijziging w, InstellingenOpslag opslag, SpotIndex index, CancellationToken ct) =>
{
    var url = w.Url?.Trim() ?? "";
    if (url.Length > 0 && (url.Length > 500 || !CentraleBlacklist.GeldigAdres(url))) return Results.BadRequest(new Fouten(new() { ["url"] = "Vul een geldig http(s)-adres in." }));
    var i = opslag.LeesInstellingen();
    if (url != i.BlacklistUrl) await index.ZetZwartelijstAsync([], "", ct);          // andere (of geen) bron: oude lijst weg
    opslag.Bewaar(i with { BlacklistUrl = url }, opslag.LeesGeheimen());
    return Results.Ok(Blacklist(opslag, index));
});
app.MapPost("/api/instellingen/blacklist/bijwerken", async (InstellingenOpslag opslag, SpotIndex index, CentraleBlacklist lijst, CancellationToken ct) =>
{
    var url = opslag.LeesInstellingen().BlacklistUrl;
    if (url.Length == 0) return Results.Json(new Melding("Stel eerst een adres in."), ServerJson.Default.Melding, statusCode: 409);
    try { await lijst.BijwerkenAsync(url, ct); return Results.Ok(Blacklist(opslag, index)); }
    catch (BlacklistFout e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapGet("/api/instellingen/sabnzbd", (InstellingenOpslag opslag) =>
{
    var i = opslag.LeesInstellingen().SabnzbdOfStandaard;
    var g = opslag.LeesGeheimen();
    return Results.Json(new SabnzbdDto(i.Url, !string.IsNullOrWhiteSpace(g.SabnzbdApiSleutel), i.Aan), ServerJson.Default.SabnzbdDto);
});
app.MapGet("/api/instellingen/downloadmap", (InstellingenOpslag opslag, DownloadBeheer downloads) =>
{
    var pad = opslag.LeesInstellingen().DownloadMap;
    if (pad is null) Directory.CreateDirectory(downloads.DownloadMapPad);
    return Results.Json(new DownloadMapDto(pad ?? downloads.DownloadMapPad, pad is not null, Path.Combine(data, "download")), ServerJson.Default.DownloadMapDto);
});
app.MapGet("/api/instellingen/updates", (InstellingenOpslag opslag, ServerUpdateBeheer updates) =>
    Results.Json(new ServerUpdatesDto(opslag.LeesInstellingen().ServerUpdatesOfStandaard.Automatisch, updates.Status), ServerJson.Default.ServerUpdatesDto));
app.MapPut("/api/instellingen/updates", (ServerUpdatesWijziging w, InstellingenOpslag opslag) =>
{
    var instellingen = opslag.LeesInstellingen();
    opslag.Bewaar(instellingen with { ServerUpdates = new ServerUpdateInstellingen(w.Automatisch) }, opslag.LeesGeheimen());
    return Results.NoContent();
});
app.MapPost("/api/instellingen/updates/controleren", async (ServerUpdateBeheer updates, CancellationToken ct) =>
    Results.Json(await updates.ControleerAsync(ct), ServerJson.Default.ServerUpdateStatus));
app.MapGet("/api/instellingen/mappen", (string? pad) =>
{
    try
    {
        if (string.IsNullOrWhiteSpace(pad))
        {
            var roots = OperatingSystem.IsWindows()
                ? DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => d.RootDirectory.FullName).Order(StringComparer.OrdinalIgnoreCase).ToArray()
                : [Path.GetPathRoot(AppContext.BaseDirectory) ?? Path.DirectorySeparatorChar.ToString()];
            return Results.Json(new ServerMappenDto(null, null, roots), ServerJson.Default.ServerMappenDto);
        }
        var huidig = Path.GetFullPath(pad);
        if (!Directory.Exists(huidig)) return Results.NotFound(new Melding("Deze map bestaat niet of is niet bereikbaar op de server."));
        var parent = Directory.GetParent(huidig.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.FullName;
        var mappen = Directory.EnumerateDirectories(huidig)
            .Select(p => new DirectoryInfo(p))
            .Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0)
            .Select(d => d.FullName).Order(StringComparer.OrdinalIgnoreCase).Take(500).ToArray();
        return Results.Json(new ServerMappenDto(huidig, parent, mappen), ServerJson.Default.ServerMappenDto);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
    { return Results.BadRequest(new Melding("De server kan deze map niet lezen.")); }
});
app.MapPut("/api/instellingen/downloadmap", (DownloadMapWijziging w, InstellingenOpslag opslag, DownloadBeheer downloads) =>
{
    var huidig = opslag.LeesInstellingen();
    string? pad = w.Wissen ? null : string.IsNullOrWhiteSpace(w.Map) ? huidig.DownloadMap : null;
    if (!string.IsNullOrWhiteSpace(w.Map))
    {
        try { pad = Path.GetFullPath(w.Map.Trim()); }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException or PathTooLongException)
        { return Results.Json(new Melding("De downloadmap is ongeldig."), ServerJson.Default.Melding, statusCode: 400); }
        if (pad.Length > 2048) return Results.Json(new Melding("Het pad van de downloadmap is te lang."), ServerJson.Default.Melding, statusCode: 400);
    }
    try
    {
        if (pad is not null)
        {
            Directory.CreateDirectory(pad);
            var proef = Path.Combine(pad, $".nzbstreamer-schrijfproef-{Guid.NewGuid():N}");
            try
            {
                using var bestand = new FileStream(proef, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.WriteThrough);
                bestand.WriteByte(0);
                bestand.Flush(flushToDisk: true);
            }
            finally { if (File.Exists(proef)) File.Delete(proef); }
        }
        downloads.ZetDownloadMap(pad);
    }
    catch (InvalidOperationException e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 409); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Results.Json(new Melding("NZBstreamer kan niet naar de gekozen downloadmap schrijven."), ServerJson.Default.Melding, statusCode: 400); }
    opslag.Bewaar(huidig with { DownloadMap = pad }, opslag.LeesGeheimen());
    return Results.Json(new DownloadMapDto(pad ?? downloads.DownloadMapPad, pad is not null, Path.Combine(data, "download")), ServerJson.Default.DownloadMapDto);
});
app.MapPut("/api/instellingen/sabnzbd", (SabnzbdWijziging w, InstellingenOpslag opslag) =>
{
    var url = w.Url?.Trim().TrimEnd('/') ?? "";
    if (url.Length > 0 && (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(u.UserInfo) || !string.IsNullOrEmpty(u.Query) || !string.IsNullOrEmpty(u.Fragment)))
        return Results.Json(new Fouten(new() { ["url"] = "Vul een geldig http(s)-adres in zonder gebruikersnaam of wachtwoord." }), ServerJson.Default.Fouten, statusCode: 400);
    if (w.ApiSleutel is { Length: > 1000 }) return Results.Json(new Fouten(new() { ["apiSleutel"] = "API-sleutel is te lang." }), ServerJson.Default.Fouten, statusCode: 400);
    var i = opslag.LeesInstellingen();
    var g = opslag.LeesGeheimen();
    // Ander adres: de oude sleutel niet meesturen naar een andere server.
    var zelfdeAdres = string.Equals(url, i.SabnzbdOfStandaard.Url, StringComparison.OrdinalIgnoreCase);
    var sleutel = w.SleutelWissen ? null : !string.IsNullOrWhiteSpace(w.ApiSleutel) ? w.ApiSleutel.Trim() : zelfdeAdres ? g.SabnzbdApiSleutel : null;
    var aan = w.Aan ?? i.SabnzbdOfStandaard.Aan;
    opslag.Bewaar(i with { Sabnzbd = new SabnzbdInstellingen(url, aan) }, g with { SabnzbdApiSleutel = sleutel });
    return Results.Json(new SabnzbdDto(url, !string.IsNullOrWhiteSpace(sleutel), aan), ServerJson.Default.SabnzbdDto);
});
app.MapPost("/api/instellingen/sabnzbd/test", async (SabnzbdWijziging? w, InstellingenOpslag opslag, CancellationToken ct) =>
{
    var i = opslag.LeesInstellingen().SabnzbdOfStandaard;
    var url = w?.Url?.Trim().TrimEnd('/') ?? i.Url;
    var geheimen = opslag.LeesGeheimen();
    var sleutel = !string.IsNullOrWhiteSpace(w?.ApiSleutel) ? w.ApiSleutel.Trim()
        : string.Equals(url, i.Url, StringComparison.OrdinalIgnoreCase) ? geheimen.SabnzbdApiSleutel : null;
    if (!new SabnzbdInstellingen(url).Ingesteld || string.IsNullOrWhiteSpace(sleutel)) return Results.Json(new Melding("Vul een geldig SABnzbd-adres en de API-sleutel in."), ServerJson.Default.Melding, statusCode: 400);
    try { var q = await SabnzbdApi.WachtrijAsync(url, sleutel, ct); return Results.Ok(new TestUitslag(true, null, $"Verbonden met SABnzbd ({q.Items.Count} taken in de wachtrij)", 0)); }
    catch (SabnzbdFout e) { return Results.Json(new TestUitslag(false, null, e.Message, 0), ServerJson.Default.TestUitslag, statusCode: 502); }
});
app.MapGet("/api/spots/beste", (string groep, SpotIndex index, InstellingenOpslag opslag) =>
    ReleaseKeuze.Kies(index.Zoek(new SpotZoekVraag(Groep: groep, PerPagina: 200)).Spots, opslag.LeesInstellingen().ReleaseOfStandaard) is { } s
        ? Results.Ok(s)
        : Results.Json(new Melding("Geen versie past binnen je voorkeuren (resolutie of grootte)."), ServerJson.Default.Melding, statusCode: 404));
// Posters en filminfo (2.5): TMDB met de eigen sleutel van de gebruiker. Sleutel nooit terugsturen of loggen.
app.MapGet("/api/instellingen/metadata", (InstellingenOpslag opslag) =>
{
    var m = opslag.LeesInstellingen().MetadataOfStandaard;
    var g=opslag.LeesGeheimen();
    return new MetadataDto(m.Aan, m.Taal, !string.IsNullOrEmpty(g.TmdbSleutel),!string.IsNullOrEmpty(g.CijferSleutel),!string.IsNullOrEmpty(g.SteamSleutel));
});
app.MapPut("/api/instellingen/metadata", (MetadataWijziging w, InstellingenOpslag opslag) =>
{
    if (w.Taal is not { Length: >= 2 and <= 10 } || !w.Taal.All(ch => char.IsAsciiLetter(ch) || ch == '-'))
        return Results.BadRequest(new Fouten(new() { ["taal"] = "Taal als nl-NL of en-US." }));
    if (w.Sleutel is { Length: > 1000 }) return Results.BadRequest(new Fouten(new() { ["sleutel"] = "Sleutel is te lang." }));
    if (w.CijferSleutel is { Length: > 1000 }) return Results.BadRequest(new Fouten(new() { ["cijferSleutel"] = "Sleutel is te lang." }));
    if (w.SteamSleutel is { Length: > 200 }) return Results.BadRequest(new Fouten(new() { ["steamSleutel"] = "Steam-sleutel is te lang." }));
    var geheimen = opslag.LeesGeheimen();
    if (w.Sleutel is not null) geheimen = geheimen with { TmdbSleutel = w.Sleutel.Trim().Length == 0 ? null : w.Sleutel.Trim() };
    if (w.CijferSleutel is not null) geheimen = geheimen with { CijferSleutel = w.CijferSleutel.Trim().Length == 0 ? null : w.CijferSleutel.Trim() };
    if (w.SteamSleutel is not null) geheimen = geheimen with { SteamSleutel = w.SteamSleutel.Trim().Length == 0 ? null : w.SteamSleutel.Trim() };
    opslag.Bewaar(opslag.LeesInstellingen() with { Metadata = new MetadataInstellingen(w.Aan, w.Taal) }, geheimen);
    return Results.NoContent();
});
app.MapPost("/api/instellingen/metadata/test", async (MetadataTestVerzoek? w, NZBstreamer.Core.Metadata.Tmdb tmdb, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(w?.Sleutel) && !tmdb.Ingesteld) return Results.Json(new Melding("Vul eerst een TMDB-sleutel in."), ServerJson.Default.Melding, statusCode: 400);
    try { await tmdb.TestAsync(w?.Sleutel, ct); return Results.Json(new Melding("TMDB-sleutel werkt."), ServerJson.Default.Melding); }
    catch (NZBstreamer.Core.Metadata.TmdbFout e) when (e.Status == System.Net.HttpStatusCode.Unauthorized)
    { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 400); }
    catch (Exception e) when (e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException)
    { return Results.Json(new Melding("TMDB niet bereikbaar."), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapPost("/api/instellingen/metadata/cijfer-test", async (MetadataTestVerzoek? w, MdbListRatings ratings, CancellationToken ct) =>
    await ratings.TestSleutelAsync(w?.Sleutel, ct)
        ? Results.Json(new Melding("MDBList-sleutel werkt."), ServerJson.Default.Melding)
        : Results.Json(new Melding("MDBList-sleutel is ongeldig of MDBList is niet bereikbaar."), ServerJson.Default.Melding, statusCode: 400));
// Info per spot (alleen beeld, categorie 0). Meerdere tegelijk voor de posterwand: POST met ids (max 50), 4 tegelijk.
app.MapPost("/api/spots/info", async (InfoVerzoek v, SpotIndex index, InstellingenOpslag opslag, NZBstreamer.Core.Metadata.Tmdb tmdb, CancellationToken ct) =>
{
    if (!opslag.LeesInstellingen().MetadataOfStandaard.Aan || !tmdb.Ingesteld)
        return Results.Json(new Melding("Posters staan uit of er is geen TMDB-sleutel."), ServerJson.Default.Melding, statusCode: 503);
    var ids = (v.Ids ?? []).Where(i => !string.IsNullOrWhiteSpace(i)).Distinct().Take(50).ToList();
    var uit = new System.Collections.Concurrent.ConcurrentDictionary<string, NZBstreamer.Core.Metadata.FilmInfo?>();
    try
    {
        await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (id, c) =>
            uit[id] = index.TitelVan(id) is { Categorie: 0 } s ? await tmdb.ZoekAsync(s.Titel, c) : null);
    }
    catch (NZBstreamer.Core.Metadata.TmdbFout e) when (e.Status == System.Net.HttpStatusCode.Unauthorized)
    { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 503); }
    catch (Exception e) when (e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { }  // wat lukte gaat mee
    return Results.Ok(ids.Select(i => new SpotInfo(i, uit.GetValueOrDefault(i))).ToList());
});
// Cast en "meer zoals dit" voor de detailpagina; verwante titels alleen als er ook een eigen spot van is.
app.MapGet("/api/spots/{messageId}/extra", async (string messageId, SpotIndex index, InstellingenOpslag opslag, NZBstreamer.Core.Metadata.Tmdb tmdb, CancellationToken ct) =>
{
    if (!opslag.LeesInstellingen().MetadataOfStandaard.Aan || !tmdb.Ingesteld)
        return Results.Json(new Melding("Posters staan uit of er is geen TMDB-sleutel."), ServerJson.Default.Melding, statusCode: 503);
    var leeg = new SpotExtra([], [], []);
    if (index.TitelVan(messageId) is not { Categorie: 0 } s) return Results.Ok(leeg);
    try
    {
        if (await tmdb.ZoekAsync(s.Titel, ct) is not { } info) return Results.Ok(leeg);
        var extra = await tmdb.ExtraAsync(info, ct);
        return Results.Ok(new SpotExtra(extra.Regie, extra.Cast, NZBstreamer.Core.Metadata.Tmdb.InEigenSpots(extra.Verwant, index)));
    }
    catch (NZBstreamer.Core.Metadata.TmdbFout e) when (e.Status == System.Net.HttpStatusCode.Unauthorized)
    { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 503); }
    catch (Exception e) when (e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
    { return Results.Json(new Melding("TMDB niet bereikbaar."), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapGet("/api/spots/{messageId}/steam", async (string messageId,int? appid,SpotIndex index,InstellingenOpslag opslag,GebruikersOpslag users,HttpContext ctx,ISteamApi steam,CancellationToken ct) =>
{
    var spot=index.TitelVan(messageId);
    if(spot is null||spot.Value.Categorie!=2)return Results.NotFound();
    var key=users.AccountsAan
        ? users.LeesSteamSleutel(((GebruikerSessie)ctx.Items[GebruikersOpslag.ContextSleutel]!).Gebruiker.Id)
        : opslag.LeesGeheimen().SteamSleutel;
    if(string.IsNullOrWhiteSpace(key))return Results.NoContent();
    try { return await steam.ZoekAsync(spot.Value.Titel,appid,key,ct) is { } result?Results.Ok(result):Results.NotFound(); }
    catch(SteamApiFout e) when(e.Status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized){return Results.BadRequest(new Melding("Steam AppID of API-sleutel is ongeldig."));}
    catch(SteamApiFout){return Results.Json(new Melding("Steam is tijdelijk niet bereikbaar."),ServerJson.Default.Melding,statusCode:502);}
});
// Usenet-beschikbaarheid (5.8): uitslagen, nu controleren, en bij gaten de beste andere versie van dezelfde film.
app.MapGet("/api/beschikbaarheid", (NZBstreamer.Core.Controle.Beschikbaarheid controle) => controle.Lijst());
app.MapGet("/api/nzb/{id}/beschikbaarheid", (string id, NZBstreamer.Core.Controle.Beschikbaarheid controle, SpotIndex index, InstellingenOpslag opslag) =>
    controle.Laatste(id) is { } u ? Results.Ok(BeschikbaarheidDto.Van(u, index, opslag)) : Results.NotFound());
app.MapPost("/api/nzb/{id}/beschikbaarheid", async (string id, NzbOpslag nzbs, Verbindingen verbindingen, NZBstreamer.Core.Controle.Beschikbaarheid controle,
    SpotIndex index, InstellingenOpslag opslag, CancellationToken ct) =>
{
    if (nzbs.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try { return Results.Ok(BeschikbaarheidDto.Van(await controle.ControleerAsync(id, nzb, verbindingen.Sync, ct, opslag.LeesInstellingen().ControleOfStandaard.MaxGelijktijdigeControles(DateTime.Now)), index, opslag)); }
    catch (NntpFout e) { return Results.Json(new Melding($"Newsserver: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapGet("/api/instellingen/controle", (InstellingenOpslag opslag) => opslag.LeesInstellingen().ControleOfStandaard);
app.MapPut("/api/instellingen/controle", (ControleInstellingen c, InstellingenOpslag opslag) =>
{
    var fouten = new Dictionary<string, string>();
    if (c.Uur is < 0 or > 23) fouten["uur"] = "Kies een uur van 0 tot 23.";
    if (c.Dagen is < 1 or > 365) fouten["dagen"] = "Kies 1 tot 365 dagen.";
    if (c.DagGelijktijdigeControles is < 1 or > 16) fouten["dagGelijktijdigeControles"] = "Kies 1 tot 16 gelijktijdige controles.";
    if (c.NachtGelijktijdigeControles is < 1 or > 16) fouten["nachtGelijktijdigeControles"] = "Kies 1 tot 16 gelijktijdige controles.";
    if (fouten.Count > 0) return Results.BadRequest(new Fouten(fouten));
    opslag.Bewaar(opslag.LeesInstellingen() with { Controle = c }, opslag.LeesGeheimen());
    return Results.NoContent();
});
// Streamingbibliotheek (5.4): .strm-bestanden voor Jellyfin/Kodi/Emby. Naam uit TMDB als dat aan staat, anders uit de release.
app.MapGet("/api/instellingen/bibliotheek", (InstellingenOpslag opslag) => opslag.LeesInstellingen().BibliotheekOfStandaard);
app.MapPut("/api/instellingen/bibliotheek", (BibliotheekInstellingen b, InstellingenOpslag opslag) =>
{
    var fouten = new Dictionary<string, string>();
    if (b.Map is { Length: > 0 } m && (!Path.IsPathFullyQualified(m) || m.Length > 400)) fouten["map"] = "Vul een volledig pad in, bijv. D:\\Media\\NZB of /media/nzb.";
    if (b.BasisUrl is { Length: > 0 } u && (!Uri.TryCreate(u, UriKind.Absolute, out var adres) || adres.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(adres.Query)))
        fouten["basisUrl"] = "Vul het adres van deze server in zoals Jellyfin het ziet, bijv. http://192.168.1.10:8100.";
    if (b.TerugkijkDagen is < 1 or > 365) fouten["terugkijkDagen"] = "Kies 1 tot 365 dagen.";
    if (b.MaxPerRonde is < 1 or > 100) fouten["maxPerRonde"] = "Kies 1 tot 100.";
    if (b.Automatisch && (string.IsNullOrWhiteSpace(b.Map) || string.IsNullOrWhiteSpace(b.BasisUrl))) fouten["automatisch"] = "Vul eerst de map en het serveradres in.";
    if (fouten.Count > 0) return Results.BadRequest(new Fouten(fouten));
    opslag.Bewaar(opslag.LeesInstellingen() with { Bibliotheek = b with { Map = b.Map?.Trim() is { Length: > 0 } mm ? mm : null, BasisUrl = b.BasisUrl?.Trim().TrimEnd('/') is { Length: > 0 } uu ? uu : null } }, opslag.LeesGeheimen());
    return Results.NoContent();
});
app.MapGet("/api/bibliotheek", (NZBstreamer.Core.Bibliotheek.StrmBibliotheek bib) => bib.Lijst());
app.MapPost("/api/bibliotheek", async (BibliotheekVerzoek v, InstellingenOpslag opslag, NzbOpslag nzbs, SpotIndex index, NZBstreamer.Core.Metadata.Tmdb tmdb,
    NZBstreamer.Core.Bibliotheek.StrmBibliotheek bib, CancellationToken ct) =>
{
    var inst = opslag.LeesInstellingen();
    if (!inst.BibliotheekOfStandaard.Ingesteld) return Results.Json(new Melding("Stel eerst de bibliotheekmap en het serveradres in."), ServerJson.Default.Melding, statusCode: 409);
    if (v.NzbId is null || nzbs.Lees(v.NzbId) is not { } nzb) return Results.NotFound();
    // Naam: spottitel, anders de videobestandsnaam.
    var naam = index.SpotVanNzb(v.NzbId) is { } spot && index.TitelVan(spot) is { } t ? t.Titel
        : Path.GetFileNameWithoutExtension((NzbOpslag.KiesVideo(nzb) ?? nzb.Bestanden[0]).Bestandsnaam);
    NZBstreamer.Core.Metadata.FilmInfo? info = null;
    if (inst.MetadataOfStandaard.Aan && tmdb.Ingesteld)
        try { info = await tmdb.ZoekAsync(naam, ct); }
        catch (Exception e) when (e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { }
    var b = inst.BibliotheekOfStandaard;
    try { return Results.Ok(bib.VoegToe(b.Map!, b.BasisUrl!, v.NzbId, naam, info?.Titel is { Length: > 0 } ti ? ti : null, info?.Jaar, index.SpotVanNzb(v.NzbId) is { } sp ? index.GroepVan(sp) : null)); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    { return Results.Json(new Melding($"Kan niet schrijven in de bibliotheekmap: {e.Message}"), ServerJson.Default.Melding, statusCode: 500); }
});
app.MapDelete("/api/bibliotheek/{nzbId}", (string nzbId, InstellingenOpslag opslag, NZBstreamer.Core.Bibliotheek.StrmBibliotheek bib) =>
{
    var b = opslag.LeesInstellingen().BibliotheekOfStandaard;
    if (b.Map is null) return Results.NotFound();
    try { return bib.Verwijder(b.Map, nzbId) ? Results.NoContent() : Results.NotFound(); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    { return Results.Json(new Melding($"Kan niet verwijderen: {e.Message}"), ServerJson.Default.Melding, statusCode: 500); }
});
// Wachtwoordboek (5.7). Wachtwoorden nooit loggen; DELETE met query-parameters (geen pad: geen wachtwoord in route-logs).
app.MapGet("/api/wachtwoorden", (WachtwoordBoek boek) => boek.Lijst());
app.MapPost("/api/wachtwoorden", (WachtwoordVerzoek v, WachtwoordBoek boek) =>
    boek.VoegToe(v.Wachtwoord) ? Results.NoContent()
        : Results.Json(new Melding("Vul een wachtwoord in van hooguit 128 tekens."), ServerJson.Default.Melding, statusCode: 400));
app.MapDelete("/api/wachtwoorden", (string wachtwoord, string? afzender, WachtwoordBoek boek) =>
    boek.Verwijder(wachtwoord, afzender) ? Results.NoContent() : Results.NotFound());
app.MapGet("/api/instellingen/wachtwoorden", (InstellingenOpslag opslag) => opslag.LeesInstellingen().WachtwoordenOfStandaard);
app.MapPut("/api/instellingen/wachtwoorden", (WachtwoordInstellingen w, InstellingenOpslag opslag) =>
{
    if (w.MaxKandidaten is < 1 or > 50) return Results.BadRequest(new Fouten(new() { ["maxKandidaten"] = "Kies 1 tot 50." }));
    opslag.Bewaar(opslag.LeesInstellingen() with { Wachtwoorden = w }, opslag.LeesGeheimen());
    return Results.NoContent();
});
// Achtergrond (2.8): periode, vooraf laden, sync-interval. Periode geldt voor de eerste keer (en na "opnieuw opbouwen").
app.MapGet("/api/instellingen/achtergrond", (InstellingenOpslag opslag) => opslag.LeesInstellingen().AchtergrondOfStandaard);
app.MapPut("/api/instellingen/achtergrond", (AchtergrondInstellingen a, InstellingenOpslag opslag) =>
{
    var fouten = new Dictionary<string, string>();
    if (a.PeriodeDagen is < 1 or > 36500) fouten["periodeDagen"] = "Kies 1 dag tot 100 jaar, of leeg voor alles.";
    if (a.SyncMinuten is < 0 or > 1440) fouten["syncMinuten"] = "Kies 0 (alleen met de hand) tot 1440 minuten.";
    if (fouten.Count > 0) return Results.BadRequest(new Fouten(fouten));
    opslag.Bewaar(opslag.LeesInstellingen() with { Achtergrond = a }, opslag.LeesGeheimen());
    return Results.NoContent();
});
app.MapGet("/api/instellingen/meilisearch", (MeilisearchZoeker meilisearch) =>
    Results.Json(meilisearch.Status(), ServerJson.Default.MeilisearchInstellingenStatus));
app.MapPut("/api/instellingen/meilisearch", async (MeilisearchInstellingenVerzoek v, MeilisearchZoeker meilisearch, CancellationToken ct) =>
{
    if (v.Url is null || v.Url.Length > 512 || v.IndexNaam is null || v.IndexNaam.Length is < 1 or > 128 ||
        v.IndexNaam.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch is not ('_' or '-')))
        return Results.BadRequest(new Melding("Vul een geldige URL en een indexnaam met letters, cijfers, _ of - in."));
    if (v.Aan && (!Uri.TryCreate(v.Url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(u.UserInfo) || !string.IsNullOrEmpty(u.Query) || !string.IsNullOrEmpty(u.Fragment)))
        return Results.BadRequest(new Melding("De Meilisearch-URL moet een http- of https-adres zonder gebruikersnaam of query zijn."));
    if (v.ApiSleutel is { Length: > 2000 }) return Results.BadRequest(new Melding("De API-sleutel is te lang."));
    await meilisearch.OpslaanAsync(v, ct);
    return Results.Json(meilisearch.Status(), ServerJson.Default.MeilisearchInstellingenStatus);
});

var inst = app.MapGroup("/api/instellingen/verbindingen");
inst.MapGet("", (InstellingenOpslag opslag) =>
{
    var v = opslag.LeesInstellingen().Verbindingen;
    return VerbindingenDto.Van(v, !string.IsNullOrEmpty(opslag.LeesGeheimen().NewsWachtwoord), opslag.LeesInstellingen().Bijnaam);
});
inst.MapPut("", async (VerbindingenWijziging w, InstellingenOpslag opslag, Verbindingen verbindingen, StreamSessies sessies) =>
{
    var v = w.NaarInstellingen();
    var fouten = Verbindingen.Controleer(v);
    if (w.Bijnaam?.Trim().Length > 64) fouten["bijnaam"] = "De bijnaam mag maximaal 64 tekens bevatten.";
    if (fouten.Count > 0) return Results.BadRequest(new Fouten(fouten));
    var geheimen = opslag.LeesGeheimen();
    if (w.Wachtwoord is not null) geheimen = geheimen with { NewsWachtwoord = w.Wachtwoord.Length == 0 ? null : w.Wachtwoord };
    var huidig = opslag.LeesInstellingen();
    opslag.Bewaar(huidig with { Verbindingen = v, Bijnaam = w.Bijnaam is null ? huidig.Bijnaam : w.Bijnaam.Trim() is { Length: > 0 } naam ? naam : "Anoniem" }, geheimen);
    sessies.Leeg();
    await verbindingen.VernieuwAsync();
    return Results.NoContent();
});
inst.MapPost("/test", async (VerbindingenWijziging w, InstellingenOpslag opslag, CancellationToken ct) =>
{
    var v = w.NaarInstellingen();
    if (Verbindingen.Controleer(v) is { Count: > 0 } fouten) return Results.BadRequest(new Fouten(fouten));
    var ww = w.Wachtwoord ?? opslag.LeesGeheimen().NewsWachtwoord;
    return Results.Ok(await Verbindingen.TestAsync(v, string.IsNullOrEmpty(ww) ? null : ww, ct));
});

// Spots (2.1–2.3): elke 5 minuten nieuwe koppen ophalen; zoeken in SQLite/FTS5.
app.MapGet("/api/spots", async (string? q, int? categorie, string? sub, string? poster, int? pagina, int? perPagina, bool? gegroepeerd, string? groep, string? veld, string? jaar, string? sorteer, bool? oplopend, bool? bewaard, DateTimeOffset? sinds, double? minimumCijfer, string? spotterIds, string? beginletter, HttpContext ctx, SpotIndex index, GebruikersOpslag gebruikers, MeilisearchZoeker meilisearch, ILoggerFactory loggerFactory, CancellationToken ct) =>
{
    var performance = loggerFactory.CreateLogger("Performance.SQLite");
    SpotLijst ZoekSQLite(SpotZoekVraag v)
    {
        var klok = Stopwatch.StartNew();
        var resultaat = index.Zoek(v);
        klok.Stop();
        if (klok.Elapsed >= TimeSpan.FromMilliseconds(250))
            performance.LogWarning("Trage SQLite-spotzoekopdracht: categorie {Categorie}, pagina {Pagina}, gegroepeerd {Gegroepeerd}, {DuurMs} ms", v.Categorie, v.Pagina, v.Gegroepeerd, klok.ElapsedMilliseconds);
        return resultaat;
    }
    var vraag = new SpotZoekVraag(q, categorie, sub?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        poster, pagina ?? 1, perPagina ?? 50, gegroepeerd ?? false, groep, veld, jaar, sorteer, oplopend, bewaard ?? false,     // zonder accounts geldt de gedeelde lijst
        bewaard == true && ctx.Items[GebruikersOpslag.ContextSleutel] is GebruikerSessie gs && gebruikers.AccountsAan ? gebruikers.BewaardeIds(gs.Gebruiker.Id) : null, sinds, minimumCijfer,
        spotterIds is null ? null : spotterIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(100).ToArray(), beginletter);
    var hits = await meilisearch.ZoekIdsAsync(vraag, ct);
    if (hits is null || hits.Ids.Count == 0) return Results.Ok(ZoekSQLite(vraag));
    var offset = (Math.Max(1, vraag.Pagina) - 1) * Math.Clamp(vraag.PerPagina, 1, 200);
    var ids = hits.Ids.Distinct(StringComparer.Ordinal).ToArray();
    var gevonden = new Dictionary<string, SpotRij>(StringComparer.Ordinal);
    for (var start = 0; start < ids.Length; start += 200)
    {
        var batch = ZoekSQLite(vraag with { Tekst = null, ZoekIds = ids.Skip(start).Take(200).ToArray(), Pagina = 1, PerPagina = 200 });
        foreach (var spot in batch.Spots) gevonden[spot.MessageId] = spot;
    }
    var gerangschikt = ids.Where(gevonden.ContainsKey).Select(id => gevonden[id]).ToArray();
    return Results.Ok(new SpotLijst(hits.Totaal, gerangschikt.Skip(offset).Take(Math.Clamp(vraag.PerPagina, 1, 200)).ToArray()));
});
app.MapGet("/api/spots/sync", (SpotSync sync) => sync.Status);
// Menu en bovenbalk: nieuwe spots per categorie (standaard 24 uur) en actiefste spotters (standaard 72 uur).
app.MapGet("/api/spots/aantallen", (int? uren, int? spotterUren, SpotIndex index) =>
    index.Aantallen(DateTimeOffset.UtcNow.AddHours(-Math.Clamp(uren ?? 24, 1, 24 * 31)), DateTimeOffset.UtcNow.AddHours(-Math.Clamp(spotterUren ?? 72, 1, 24 * 31))));
app.MapGet("/api/spots/series-aantallen", (SpotIndex index) => index.SerieAantallen());
// Blokkeren (2.6): op spotter-id; spots en reacties van geblokkeerde spotters verdwijnen uit de lijsten.
app.MapGet("/api/spots/geblokkeerd", (SpotIndex index) => index.Blokkades());
app.MapPost("/api/spots/geblokkeerd", async (BlokkeerVerzoek v, SpotIndex index, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(v.SpotterId) || v.SpotterId.Length > 64)
        return Results.Json(new Melding("Spotter-id ontbreekt of is ongeldig."), ServerJson.Default.Melding, statusCode: 400);
    await index.BlokkeerAsync(v.SpotterId.Trim(), v.Poster?.Trim(), v.Reden?.Trim(), ct);
    return Results.NoContent();
});
app.MapDelete("/api/spots/geblokkeerd/{spotterId}", async (string spotterId, SpotIndex index, CancellationToken ct) =>
    await index.DeblokkeerAsync(spotterId, ct) ? Results.NoContent() : Results.NotFound());
// Eigen lijst (watchlist): ids opvragen, spot erop zetten of eraf halen. De lijst zelf: /api/spots?bewaard=true.
app.MapGet("/api/spots/bewaard", (HttpContext ctx, SpotIndex index, GebruikersOpslag users) => users.AccountsAan && ctx.Items[GebruikersOpslag.ContextSleutel] is GebruikerSessie gs ? users.BewaardeIds(gs.Gebruiker.Id) : index.Bewaard());
app.MapPut("/api/spots/{messageId}/bewaard", async (string messageId, HttpContext ctx, SpotIndex index, GebruikersOpslag users, CancellationToken ct) =>
{
    if (messageId.Length > 250) return Results.BadRequest();
    if (users.AccountsAan && ctx.Items[GebruikersOpslag.ContextSleutel] is GebruikerSessie gs) users.ZetBewaard(gs.Gebruiker.Id, messageId, true);
    else await index.ZetBewaardAsync(messageId, true, ct);
    return Results.NoContent();
});
app.MapDelete("/api/spots/{messageId}/bewaard", async (string messageId, HttpContext ctx, SpotIndex index, GebruikersOpslag users, CancellationToken ct) =>
{
    if (users.AccountsAan && ctx.Items[GebruikersOpslag.ContextSleutel] is GebruikerSessie gs) users.ZetBewaard(gs.Gebruiker.Id, messageId, false);
    else await index.ZetBewaardAsync(messageId, false, ct);
    return Results.NoContent();
});
// Detail (2.3): volledige spot van de newsserver. NZB → in de NZB-opslag (dan werken speler en downloaden meteen).
var spot = app.MapGroup("/api/spots/{messageId}");
spot.MapGet("", async (string messageId, Verbindingen verbindingen, SpotVoorlader voorlader, CancellationToken ct) =>
{
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try { return await voorlader.DetailAsync(messageId, ct) is { } s ? Results.Ok(s) : Results.NotFound(); }
    catch (ArtikelNietGevonden) { return Results.NotFound(); }
    catch (ArgumentException) { return Results.NotFound(); }
    catch (NntpFout e) { return Results.Json(new Melding($"Newsserver: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
});
spot.MapGet("/nfo", async (string messageId, Verbindingen verbindingen, SpotVoorlader voorlader, CancellationToken ct) =>
{
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try { return Results.Text(await voorlader.RuweNfoAsync(messageId, ct), "text/plain; charset=utf-8"); }
    catch (ArtikelNietGevonden) { return Results.NotFound(); }
    catch (ArtikelTeGrootException e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 413); }
    catch (ArgumentException) { return Results.NotFound(); }
    catch (Exception e) when (e is NntpFout or IOException or System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException) { return Results.Json(new Melding($"Newsserver: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
});
spot.MapPost("/nzb", async (string messageId, Verbindingen verbindingen, NzbOpslag opslag, SpotVoorlader voorlader, SpotIndex index, CancellationToken ct) =>
{
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try
    {
        var (uitslag, id, nzb) = await SpotNzb.HaalAsync(voorlader, verbindingen.Sync, opslag, index, messageId, ct);
        return uitslag switch
        {
            SpotNzbUitslag.Geen => Results.NotFound(),
            SpotNzbUitslag.Uitvoerbaar => Results.Json(new Melding("Deze spot bevat een programma (.exe e.d.) en is verborgen: vrijwel zeker malware."), ServerJson.Default.Melding, statusCode: 422),
            _ => Results.Ok(NzbInfo.Van(id!, nzb!)),
        };
    }
    catch (ArtikelNietGevonden) { return Results.Json(new Melding("De NZB van deze spot staat niet meer op de newsserver."), ServerJson.Default.Melding, statusCode: 404); }
    catch (Exception e) when (e is InvalidDataException or NzbFout) { return Results.Json(new Melding($"NZB van de spot is onleesbaar: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
    catch (NntpFout e) { return Results.Json(new Melding($"Newsserver: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
    // Weggevallen verbinding of tijdslimiet: een melding in plaats van een kale serverfout.
    catch (Exception e) when (e is IOException or System.Net.Sockets.SocketException || e is OperationCanceledException && !ct.IsCancellationRequested)
    { return Results.Json(new Melding("De verbinding met de newsserver viel weg. Probeer het opnieuw."), ServerJson.Default.Melding, statusCode: 502); }
});
// Afbeelding uit de cache (data/afbeeldingen); ?breedte=200|400 = verkleind (poster). Inhoud per message-id verandert nooit.
spot.MapGet("/afbeelding", async (string messageId, int? breedte, HttpContext ctx, Verbindingen verbindingen, AfbeeldingCache cache, CancellationToken ct) =>
{
    if (!verbindingen.Ingesteld) return Results.StatusCode(503);
    try
    {
        if (await cache.HaalAsync(messageId, breedte, ct) is not { } a) return Results.NotFound();
        ctx.Response.Headers.CacheControl = "public, max-age=604800, immutable";
        return Results.File(a.Pad, a.Type);
    }
    catch (Exception e) when (e is NntpFout or IOException or System.Net.Sockets.SocketException) { return Results.StatusCode(502); }
});
// Reacties: koppen staan al in de database (sync); ontbrekende teksten nu ophalen (max 50 per keer, 4 tegelijk) en bewaren.
spot.MapGet("/reacties", async (string messageId, SpotIndex index, Verbindingen verbindingen, CancellationToken ct) =>
{
    var lijst = index.Reacties(messageId);
    var open = lijst.Where(r => r.Tekst is null).TakeLast(50).ToList();
    if (open.Count > 0 && verbindingen.Ingesteld)
    {
        var gevuld = new System.Collections.Concurrent.ConcurrentDictionary<string, Reactie>();
        try
        {
            await Parallel.ForEachAsync(open, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (r, c) =>
            {
                var v = await SpotReacties.VulAanAsync(verbindingen.Overzicht, verbindingen.Sync, r, c);
                await index.ZetReactieAsync(v, c);
                gevuld[v.MessageId] = v;
            });
        }
        catch (Exception e) when (e is NntpFout or IOException) { }      // wat lukte is bewaard; de rest volgende keer
        lijst = lijst.Select(r => gevuld.GetValueOrDefault(r.MessageId, r)).ToList();
    }
    return Results.Ok(lijst.Where(r => r.Tekst is not "").ToList());     // "" = niet meer op de server
});
app.MapPost("/api/spots/sync",(SpotSync sync, Verbindingen verbindingen) =>
{
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    _ = Task.Run(() => sync.RondeAsync());
    return Results.Accepted("/api/spots/sync", sync.Status);
});

// Snelheidstest (5.9): per aantal verbindingen MB/s, met segmenten van een geüploade NZB. ?stappen=1,4,8 (max 50),
// standaard 1, 2, 4, … tot het ingestelde maximum. Elke stap ~5 s.
inst.MapPost("/snelheidstest/{nzbId}", async (string nzbId, string? stappen, InstellingenOpslag opslag, NzbOpslag nzbs, VerbruikOpslag verbruik, CancellationToken ct) =>
{
    if (nzbs.Lees(nzbId) is not { } nzb) return Results.NotFound();
    var v = opslag.LeesInstellingen().Verbindingen;
    if (string.IsNullOrWhiteSpace(v.Host)) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    var lijst = (stappen ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(s => int.TryParse(s, out var n) ? n : 0).Where(n => n is >= 1 and <= 50).Distinct().Order().ToList();
    if (lijst.Count == 0)
    {
        for (var n = 1; n < v.MaxVerbindingen; n *= 2) lijst.Add(n);
        lijst.Add(Math.Min(50, v.MaxVerbindingen));
    }
    var basis = Verbindingen.Maak(v, opslag.LeesGeheimen().NewsWachtwoord, 1);
    return Results.Ok(await Snelheidstest.MeetAsync(basis, nzb, lijst.Take(8).ToList(), TimeSpan.FromSeconds(5), ct, verbruik.BytesOntvangen));
});

// NZB uploaden (tot er een spotindex is) en streamen met HTTP Range.
app.MapPost("/api/nzb", async (HttpRequest req, NzbOpslag opslag, CancellationToken ct) =>
{
    if (req.ContentLength > NzbOpslag.MaxGrootte) return Results.StatusCode(413);
    using var buffer = new MemoryStream();
    await req.Body.CopyToAsync(buffer, ct);
    try
    {
        var (id, nzb) = opslag.Bewaar(buffer.ToArray());
        return Results.Ok(NzbInfo.Van(id, nzb));
    }
    catch (NzbFout e) { return Results.BadRequest(new Fouten(new() { ["nzb"] = e.Message })); }
});
app.MapGet("/api/nzb/{id}", (string id, NzbOpslag opslag) =>
    opslag.Lees(id) is { } nzb ? Results.Ok(NzbInfo.Van(id, nzb)) : Results.NotFound());
app.MapGet("/api/nzb/{id}/bestand", (string id, NzbOpslag opslag) =>
    opslag.LeesBytes(id) is { } bytes ? Results.File(bytes, "application/x-nzb", $"{id}.nzb") : Results.NotFound());
// SABnzbd (8.4): een bewaarde NZB naar de externe wachtrij sturen en die wachtrij beheren.
app.MapGet("/api/sabnzbd/queue", async (InstellingenOpslag opslag, CancellationToken ct) =>
{
    var i = opslag.LeesInstellingen().SabnzbdOfStandaard;
    var sleutel = opslag.LeesGeheimen().SabnzbdApiSleutel;
    if (!i.Aan || !i.Ingesteld || string.IsNullOrWhiteSpace(sleutel)) return Results.Json(new Melding("SABnzbd staat uit of is nog niet ingesteld (Instellingen)."), ServerJson.Default.Melding, statusCode: 409);
    try { return Results.Json(await SabnzbdApi.WachtrijAsync(i.Url, sleutel, ct), ServerJson.Default.SabnzbdWachtrij); }
    catch (SabnzbdFout e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapPost("/api/sabnzbd/nzb/{id}", async (string id, InstellingenOpslag opslag, NzbOpslag nzbs, CancellationToken ct) =>
{
    var i = opslag.LeesInstellingen().SabnzbdOfStandaard;
    var sleutel = opslag.LeesGeheimen().SabnzbdApiSleutel;
    if (!i.Aan || !i.Ingesteld || string.IsNullOrWhiteSpace(sleutel)) return Results.Json(new Melding("SABnzbd staat uit of is nog niet ingesteld (Instellingen)."), ServerJson.Default.Melding, statusCode: 409);
    if (nzbs.Lees(id) is not { } nzb || nzbs.LeesBytes(id) is not { } bytes) return Results.NotFound();
    var naam = nzb.Bestanden.FirstOrDefault()?.Bestandsnaam ?? $"NZB-{id}.nzb";
    try { return Results.Json(await SabnzbdApi.VoegToeAsync(i.Url, sleutel, naam, bytes, ct), ServerJson.Default.SabnzbdToevoeging, statusCode: 202); }
    catch (SabnzbdFout e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapPost("/api/sabnzbd/queue/pause", async (InstellingenOpslag opslag, CancellationToken ct) =>
{
    var i = opslag.LeesInstellingen().SabnzbdOfStandaard; var sleutel = opslag.LeesGeheimen().SabnzbdApiSleutel;
    if (!i.Aan || !i.Ingesteld || string.IsNullOrWhiteSpace(sleutel)) return Results.Json(new Melding("SABnzbd staat uit of is nog niet ingesteld (Instellingen)."), ServerJson.Default.Melding, statusCode: 409);
    try { await SabnzbdApi.ActieAsync(i.Url, sleutel, "pause", ct: ct); return Results.NoContent(); }
    catch (SabnzbdFout e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapPost("/api/sabnzbd/queue/resume", async (InstellingenOpslag opslag, CancellationToken ct) =>
{
    var i = opslag.LeesInstellingen().SabnzbdOfStandaard; var sleutel = opslag.LeesGeheimen().SabnzbdApiSleutel;
    if (!i.Aan || !i.Ingesteld || string.IsNullOrWhiteSpace(sleutel)) return Results.Json(new Melding("SABnzbd staat uit of is nog niet ingesteld (Instellingen)."), ServerJson.Default.Melding, statusCode: 409);
    try { await SabnzbdApi.ActieAsync(i.Url, sleutel, "resume", ct: ct); return Results.NoContent(); }
    catch (SabnzbdFout e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapDelete("/api/sabnzbd/queue/{id}", async (string id, InstellingenOpslag opslag, CancellationToken ct) =>
{
    var i = opslag.LeesInstellingen().SabnzbdOfStandaard; var sleutel = opslag.LeesGeheimen().SabnzbdApiSleutel;
    if (!i.Aan || !i.Ingesteld || string.IsNullOrWhiteSpace(sleutel)) return Results.Json(new Melding("SABnzbd staat uit of is nog niet ingesteld (Instellingen)."), ServerJson.Default.Melding, statusCode: 409);
    if (id.Length is < 1 or > 200 || id.Any(char.IsControl)) return Results.BadRequest(new Melding("Ongeldig SABnzbd-taaknummer."));
    try { await SabnzbdApi.ActieAsync(i.Url, sleutel, "delete", id, ct); return Results.NoContent(); }
    catch (SabnzbdFout e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
// Ondertitels uit de release (5.6): losse .srt/.vtt in de NZB, als WebVTT voor <track>.
app.MapGet("/api/nzb/{id}/ondertitels", (string id, NzbOpslag opslag) =>
    opslag.Lees(id) is { } nzb ? Results.Ok(NZBstreamer.Core.Streamen.Ondertitels.Lijst(nzb)) : Results.NotFound());
// Moviehash van de video (5.6): voor ondertitels die precies bij dit bestand passen. Leest maar 128 KB.
app.MapGet("/api/nzb/{id}/moviehash", async (string id, string? bestand, HttpRequest req, NzbOpslag opslag, Verbindingen verbindingen, StreamSessies sessies, SpotVoorlader spots, BekendeWachtwoorden bekend, CancellationToken ct) =>
{
    if (opslag.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try
    {
        var (stroom, _) = await sessies.OpenAsync(id, nzb, bestand, req.Headers["X-Wachtwoord"].FirstOrDefault(), ct, spots.WachtwoordTekst(id), bekend.Voor(id), bekend.Max);
        await using (stroom)
            return await NZBstreamer.Core.Streamen.MovieHash.BerekenAsync(stroom, ct) is { } h ? Results.Ok(new MovieHashAntwoord(h, stroom.Length)) : Results.NotFound();
    }
    catch (RarWachtwoordNodig e) { return Results.Json(new Melding(e.Message, WachtwoordNodig: true), ServerJson.Default.Melding, statusCode: 409); }
    catch (Exception e) when (e is GeenVideo or NotSupportedException) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 409); }
    catch (Exception e) when (e is NntpFout or IOException or InvalidDataException) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapGet("/api/nzb/{id}/ondertitel", async (string id, string bestand, NzbOpslag opslag, Verbindingen verbindingen, CancellationToken ct) =>
{
    if (opslag.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try
    {
        return await NZBstreamer.Core.Streamen.Ondertitels.AlsVttAsync(nzb, bestand, verbindingen.Stream, ct) is { } vtt
            ? Results.Text(vtt, "text/vtt; charset=utf-8") : Results.NotFound();
    }
    catch (Exception e) when (e is NntpFout or IOException) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
// Alle ondertitels bij één release. De route valt onder dezelfde releasegebonden stream-sleutel als de video.
app.MapGet("/api/stream/{id}/ondertitels", async (string id, NzbOpslag opslag, DownloadBeheer beheer, CancellationToken ct) =>
{
    if (!NzbOpslag.GeldigId(id) || opslag.Lees(id) is not { } nzb) return Results.NotFound();
    var aanbod = new List<OndertitelAanbod>();
    foreach (var o in Ondertitels.Lijst(nzb))
        aanbod.Add(new($"los:{o.Bestand}", "los", o.Bestand, o.Taal, o.Label, $"/api/stream/{Uri.EscapeDataString(id)}/ondertitel/los?bestand={Uri.EscapeDataString(o.Bestand)}"));
    foreach (var o in beheer.OndertitelBestanden(id))
    {
        var info = Ondertitels.Maak(o.Naam);
        aanbod.Add(new($"archief:{o.Nr}", "archief", o.Naam, info.Taal, info.Label, $"/api/stream/{Uri.EscapeDataString(id)}/ondertitel/archief/{o.Nr}"));
    }
    if (beheer.VideoPad(id) is { } video && ffprobe.Value is { } probe)
    {
        try
        {
            foreach (var o in await IngebouwdeOndertitels.LijstAsync(video, probe, ct).ConfigureAwait(false))
                aanbod.Add(new($"ingebouwd:{o.Nr}", "ingebouwd", null, o.Taal, o.Label, $"/api/stream/{Uri.EscapeDataString(id)}/ondertitel/spoor/{o.Nr}"));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or JsonException) { }
    }
    return Results.Json(aanbod.OrderBy(o => o.Taal == "nl" ? 0 : o.Taal == "en" ? 1 : 2)
        .ThenBy(o => o.Bron == "ingebouwd" ? 0 : 1).ToList(), ServerJson.Default.ListOndertitelAanbod);
});
app.MapGet("/api/stream/{id}/ondertitel/los", async (string id, string bestand, NzbOpslag opslag, Verbindingen verbindingen, CancellationToken ct) =>
{
    if (!NzbOpslag.GeldigId(id) || opslag.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try { return await Ondertitels.AlsVttAsync(nzb, bestand, verbindingen.Stream, ct).ConfigureAwait(false) is { } vtt ? Results.Text(vtt, "text/vtt; charset=utf-8") : Results.NotFound(); }
    catch (Exception e) when (e is NntpFout or IOException) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapGet("/api/stream/{id}/ondertitel/archief/{nr:int}", async (string id, int nr, DownloadBeheer beheer, CancellationToken ct) =>
{
    if (!NzbOpslag.GeldigId(id) || beheer.BestandPad(id, nr) is not { } pad) return Results.NotFound();
    return await Ondertitels.AlsVttUitBestandAsync(pad, ct).ConfigureAwait(false) is { } vtt ? Results.Text(vtt, "text/vtt; charset=utf-8") : Results.NotFound();
});
app.MapGet("/api/stream/{id}/ondertitel/spoor/{nr:int}", async (string id, int nr, DownloadBeheer beheer, CancellationToken ct) =>
{
    if (!NzbOpslag.GeldigId(id) || beheer.VideoPad(id) is not { } video || ffmpegOndertitels.Value is not { } ffmpeg || ffprobe.Value is null) return Results.NotFound();
    try { return await IngebouwdeOndertitels.AlsVttAsync(video, nr, ffmpeg, ct).ConfigureAwait(false) is { } vtt ? Results.Text(vtt, "text/vtt; charset=utf-8") : Results.NotFound(); }
    catch (Exception e) when (e is IOException or InvalidDataException or JsonException) { return Results.Json(new Melding("Het ingebouwde ondertitelspoor kon niet worden gelezen."), ServerJson.Default.Melding, statusCode: 502); }
});
// Echte inhoud van een RAR-archief (namen uit het eerste volume). Het wachtwoord gaat nooit mee terug.
app.MapGet("/api/nzb/{id}/inhoud", async (string id, HttpRequest req, NzbOpslag opslag, Verbindingen verbindingen, StreamSessies sessies, SpotVoorlader spots, BekendeWachtwoorden bekend, CancellationToken ct) =>
{
    if (opslag.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try
    {
        var namen = await sessies.InhoudAsync(nzb, req.Headers["X-Wachtwoord"].FirstOrDefault(), ct, spots.WachtwoordTekst(id), bekend.Voor(id), bekend.Max);
        return Results.Ok(new ArchiefInhoud(namen));
    }
    catch (RarWachtwoordNodig e) { return Results.Json(new Melding(e.Message, WachtwoordNodig: true), ServerJson.Default.Melding, statusCode: 409); }
    catch (Exception e) when (e is GeenVideo or NotSupportedException) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 409); }
    catch (Exception e) when (e is NntpFout or IOException or InvalidDataException) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
});

// wachtwoord: ?wachtwoord= (of header X-Wachtwoord, blijft uit logs/geschiedenis); anders uit de NZB-metadata.
app.MapGet("/api/stream/{id}", async (string id, string? bestand, string? wachtwoord, HttpRequest req, NzbOpslag opslag, Verbindingen verbindingen, StreamSessies sessies, SpotVoorlader spots, BekendeWachtwoorden bekend, CancellationToken ct) =>
{
    if (opslag.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    var ww = req.Headers["X-Wachtwoord"].FirstOrDefault() ?? wachtwoord;
    try
    {
        var (stroom, info) = await sessies.OpenAsync(id, nzb, bestand, ww, ct, spots.WachtwoordTekst(id), bekend.Voor(id), bekend.Max);
        bekend.Werkte(id, info.Wachtwoord);
        return Results.Stream(stroom, NzbOpslag.ContentType(info.Naam), enableRangeProcessing: true);
    }
    catch (GeenVideo e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 409); }
    catch (RarWachtwoordNodig e) { return Results.Json(new Melding(e.Message, WachtwoordNodig: true), ServerJson.Default.Melding, statusCode: 409); }
    catch (NotSupportedException e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 409); }
    catch (InvalidDataException e) { return Results.Json(new Melding($"RAR-archief: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
    catch (IOException e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
    catch (NntpFout e) { return Results.Json(new Melding($"Newsserver: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
});
app.MapGet("/api/stream/{id}/download/{nr:int}",(string id,int nr,DownloadBeheer beheer)=>
    NzbOpslag.GeldigId(id)&&beheer.BestandPad(id,nr) is { } pad?Results.File(pad,NzbOpslag.ContentType(pad),enableRangeProcessing:true):Results.NotFound());

// Omzetten voor de browser (5.2): MP4 met AAC. ?start=seconden om door te spoelen. Bron = eigen /api/stream via
// loopback (ffmpeg zoekt dan zelf met Range); zonder echte poort (tests) via stdin vanaf het begin.
var omzetter = new Lazy<Omzetter?>(Omzetter.Zoek);
app.MapGet("/api/stream/{id}/mp4", async (string id, string? bestand, string? wachtwoord, double? start, HttpContext ctx, NzbOpslag opslag, Verbindingen verbindingen, StreamSessies sessies, SpotVoorlader spots, BekendeWachtwoorden bekend, CancellationToken ct) =>
{
    if (opslag.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    if (omzetter.Value is not { } o) return Results.Json(new Melding("ffmpeg ontbreekt; zet het in tools/ of installeer het."), ServerJson.Default.Melding, statusCode: 501);
    var ww = ctx.Request.Headers["X-Wachtwoord"].FirstOrDefault() ?? wachtwoord;
    Stream stroom;
    try { (stroom, var info) = await sessies.OpenAsync(id, nzb, bestand, ww, ct, spots.WachtwoordTekst(id), bekend.Voor(id), bekend.Max); bekend.Werkte(id, info.Wachtwoord); }      // fouten (wachtwoord, gecomprimeerd) als JSON
    catch (RarWachtwoordNodig e) { return Results.Json(new Melding(e.Message, WachtwoordNodig: true), ServerJson.Default.Melding, statusCode: 409); }
    catch (Exception e) when (e is GeenVideo or NotSupportedException) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 409); }

    string? url = null;
    if (LoopbackAdres(ctx) is { } lus)
    {
        await stroom.DisposeAsync();
        stroom = Stream.Null;
        url = $"{lus}/api/stream/{id}" + (bestand is null ? "" : "?bestand=" + Uri.EscapeDataString(bestand));
    }
    var headers = ww is null ? new Dictionary<string, string>() : new() { ["X-Wachtwoord"] = ww };
    return Results.Stream(async uit =>
    {
        await using (stroom) await o.ZetOmAsync(url, url is null ? stroom : null, start ?? 0, headers, uit, ct);
    }, "video/mp4");
});

static string? LoopbackAdres(HttpContext ctx)
{
    if (ctx.Connection.LocalPort == 0) return null;                  // TestServer: geen echte poort
    var http = ctx.RequestServices.GetService<Microsoft.AspNetCore.Hosting.Server.IServer>()?.Features
        .Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()?.Addresses
        .FirstOrDefault(a => a.StartsWith("http://", StringComparison.Ordinal));
    if (http is null) return null;
    var poort = http[(http.LastIndexOf(':') + 1)..].TrimEnd('/');
    return int.TryParse(poort, out var p) ? $"http://127.0.0.1:{p}" : null;
}

// Overzicht van alles wat de server heeft gedownload (pagina Downloaded).
app.MapGet("/api/download", (DownloadBeheer beheer, NzbOpslag opslag, SpotIndex index) => new DownloadOverzicht(beheer.VrijeRuimte(),
    beheer.Ids().Where(NzbOpslag.GeldigId).Select(id =>
    {
        var status = beheer.Status(id) ?? new DownloadStatus("fout", 0, "Niet afgerond.");
        var bestanden = beheer.Bestanden(id);
        var spot = index.SpotVanNzb(id);
        var titel = spot is null ? null : index.TitelVan(spot)?.Titel;
        var (bytes, datum) = beheer.Omvang(id);
        return new DownloadItem(id, spot, titel ?? status.Video ?? bestanden.FirstOrDefault()?.Naam ?? opslag.Lees(id)?.Bestanden.FirstOrDefault()?.Bestandsnaam ?? id, bytes, datum, status, bestanden);
    }).OrderByDescending(i => i.Datum).ToList()));
// Eerst downloaden, dan afspelen (gecomprimeerde releases). Wachtwoord zoals bij /api/stream.
var dl = app.MapGroup("/api/download/{id}");
dl.MapPost("", (string id, string? wachtwoord, bool? alles, HttpRequest req, NzbOpslag opslag, Verbindingen verbindingen, DownloadBeheer beheer, SpotVoorlader spots, SpotIndex index, InstellingenOpslag instellingen, BekendeWachtwoorden bekend) =>
{
    if (opslag.Lees(id) is not { } nzb) return Results.NotFound();
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    var ww = req.Headers["X-Wachtwoord"].FirstOrDefault() ?? wachtwoord;
    // Te weinig ruimte (5.16): niet beginnen; geef de beste andere versie die wel past (de client opent die).
    if (beheer.Status(id) is null or { Fase: "fout" } && DownloadBeheer.Nodig(nzb) is var nodig && beheer.VrijeRuimte() is var vrij && vrij < nodig)
        return Results.Json(new GeenRuimte($"Te weinig schijfruimte: {vrij >> 20} MB vrij, ongeveer {nodig >> 20} MB nodig.", nodig, vrij,
            ReleaseKeuze.Alternatief(index, id, instellingen.LeesInstellingen().ReleaseOfStandaard, vrij, DownloadBeheer.Factor)), ServerJson.Default.GeenRuimte, statusCode: 507);
    var status = beheer.Start(id, nzb, WachtwoordKandidaten.MaakTot(bekend.Max, [ww, StreamSessies.WachtwoordUit(nzb)], WachtwoordKandidaten.UitTekst(spots.WachtwoordTekst(id)), bekend.Voor(id)), alles == true);
    return Results.Json(status, ServerJson.Default.DownloadStatus, statusCode: 202);
});
dl.MapGet("", (string id, DownloadBeheer beheer) =>
    NzbOpslag.GeldigId(id) && beheer.Status(id) is { } s ? Results.Ok(s) : Results.NotFound());
dl.MapGet("/stream", (string id, DownloadBeheer beheer) =>
    NzbOpslag.GeldigId(id) && beheer.VideoPad(id) is { } pad
        ? Results.File(pad, NzbOpslag.ContentType(pad), enableRangeProcessing: true)
        : Results.NotFound());
dl.MapGet("/bestanden", (string id, DownloadBeheer beheer) => beheer.Bestanden(id));
// Alleen op volgnummer, en altijd als download: de browser mag de inhoud nooit zelf uitvoeren.
dl.MapGet("/bestanden/{nr:int}", (string id, int nr, HttpContext ctx, DownloadBeheer beheer) =>
{
    if (beheer.BestandPad(id, nr) is not { } pad) return Results.NotFound();
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    return Results.File(pad, "application/octet-stream", Path.GetFileName(pad), enableRangeProcessing: true);
});
// Alles of een selectie (?nr=0&nr=3) als één zip, zonder comprimeren en zonder tijdelijk bestand.
dl.MapGet("/zip", (string id, int[] nr, string? naam, HttpContext ctx, DownloadBeheer beheer) =>
{
    var gekozen = nr.Length == 0 ? beheer.Bestanden(id).Select(b => b.Nr) : nr.Distinct();
    var paden = gekozen.Select(n => beheer.BestandPad(id, n)).OfType<string>().ToList();
    if (paden.Count == 0) return Results.NotFound();
    var bestandsnaam = string.Concat((naam ?? "download").Split(Path.GetInvalidFileNameChars())).Trim() is { Length: > 0 } schoon ? schoon : "download";
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpBodyControlFeature>() is { } body) body.AllowSynchronousIO = true;   // zip sluit synchroon af
    return Results.Stream(async uit =>
    {
        using var zip = new System.IO.Compression.ZipArchive(uit, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true);
        var namen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pad in paden)
        {
            var entry = Path.GetFileName(pad);
            for (var i = 2; !namen.Add(entry); i++) entry = $"{Path.GetFileNameWithoutExtension(pad)} ({i}){Path.GetExtension(pad)}";
            await using var van = File.OpenRead(pad);
            await using var naar = zip.CreateEntry(entry, System.IO.Compression.CompressionLevel.NoCompression).Open();
            await van.CopyToAsync(naar, ctx.RequestAborted);
        }
    }, "application/zip", bestandsnaam + ".zip");
});
dl.MapDelete("/bestanden/{nr:int}", (string id, int nr, string naam, DownloadBeheer beheer) =>
    NzbOpslag.GeldigId(id) && beheer.VerwijderBestand(id, nr, naam) ? Results.NoContent() : Results.NotFound());
dl.MapDelete("", (string id, DownloadBeheer beheer) =>
{
    if (!NzbOpslag.GeldigId(id)) return Results.NotFound();
    beheer.Verwijder(id);
    return Results.NoContent();
});

app.Run();

public sealed record Gezondheid(string Status, string Versie);
public sealed record DownloadItem(string Id, string? Spot, string Titel, long Bytes, DateTimeOffset Datum, DownloadStatus Status, List<DownloadBestand> Bestanden);
public sealed record DownloadOverzicht(long Vrij, List<DownloadItem> Items);
/// <summary>Foutmelding voor de client; <c>wachtwoordNodig</c> = vraag de gebruiker om een (ander) wachtwoord.</summary>
public sealed record PluginWachtwoord(string? Wachtwoord);
public sealed record AanmeldVerzoek(string? Naam, string? Wachtwoord);
public sealed record AccountModusWijziging(string? Modus, string? Naam = null, string? Wachtwoord = null, string? Bevestiging = null, string? Instelcode = null);
public sealed record EersteGebruikerVerzoek(string? Naam, string? Wachtwoord, string? Instelcode, JsonElement? Weergave = null);
public sealed record InstallatieStatus(bool Nodig, bool AccountsAan, bool HeeftGebruikers = false, bool AccountsVereist = false);
public sealed record PluginStatusWijziging(bool Ingeschakeld);
public sealed record KernNzb(string Id, string Naam);
public sealed record KernStreamAdres(string Url);
public sealed record PluginActieClient(string Plugin, string Id, string Label, string Icoon, string Bij, IReadOnlyList<int>? Categorieen, string Rol);
public sealed record ActieVerzoek(string? MessageId, string? NzbId);
public sealed record ActieAntwoord(string Melding);
public sealed record PluginImport(string? Wachtwoord, string? Bestand, string[]? PluginDoelen = null);
public sealed record TestInrichtingImport(string? Bestand);
public sealed record MovieHashAntwoord(string Hash, long Grootte);
public sealed record OndertitelAanbod(string Id, string Bron, string? Bestand, string? Taal, string Label, string Url);
public sealed record Melding(string melding, bool WachtwoordNodig = false);
public sealed record WensMeldingenEmailWijziging(bool Aan, string Host, int Poort, string? Gebruiker, string? Afzender, string? Geadresseerde, bool Tls);
public sealed record WensMeldingenTelegramWijziging(bool Aan);
public sealed record WensMeldingenWijziging(WensMeldingenEmailWijziging Email, WensMeldingenTelegramWijziging Telegram, string? SmtpWachtwoord = null, string? TelegramBotToken = null, string? TelegramChatId = null, bool WisSmtpWachtwoord = false, bool WisTelegramGegevens = false);
public sealed record WensEmailClient(bool Aan, string Host, int Poort, string? Gebruiker, string? Afzender, string? Geadresseerde, bool Tls, bool SleutelIngesteld);
public sealed record WensTelegramClient(bool Aan, bool BotTokenIngesteld, bool ChatIdIngesteld);
public sealed record WensMeldingenClient(WensEmailClient Email, WensTelegramClient Telegram);
public sealed record WensMeldingTest(string Kanaal);
public sealed record NzbBestandInfo(string Naam, long Grootte, int Segmenten, int Ontbrekend);
/// <summary><c>Wachtwoord</c> = de NZB bevat een wachtwoord (de waarde zelf wordt niet teruggestuurd).</summary>
/// <summary>507: download past niet; <c>Alternatief</c> = beste andere versie die wel past (of null).</summary>
public sealed record GeenRuimte(string Melding, long Nodig, long Vrij, SpotRij? Alternatief);
public sealed record BeschikbaarheidDto(string NzbId, int Getest, int Ontbrekend, double Percentage, bool Compleet, DateTimeOffset Wanneer, SpotRij? Alternatief, string Titel)
{
    /// <summary>Alternatief alleen bij gaten: de beste andere versie uit dezelfde groep volgens de releasevoorkeur.</summary>
    public static BeschikbaarheidDto Van(NZBstreamer.Core.Controle.Uitslag u, SpotIndex index, InstellingenOpslag opslag)
    {
        SpotRij? alt = null;
        if (!u.Compleet && index.SpotVanNzb(u.NzbId) is { } spot && index.GroepVan(spot) is { } groep)
            alt = ReleaseKeuze.Kies(index.Zoek(new SpotZoekVraag(Groep: groep, PerPagina: 200)).Spots.Where(s => s.MessageId != spot),
                opslag.LeesInstellingen().ReleaseOfStandaard);
        var titel = index.SpotVanNzb(u.NzbId) is { } s ? index.TitelVan(s)?.Titel ?? "" : "";
        return new(u.NzbId, u.Getest, u.Ontbrekend, u.Percentage, u.Compleet, u.Wanneer, alt, titel);
    }
}
public sealed record BibliotheekVerzoek(string? NzbId);
public sealed record BibliotheekHerstel(int Bijgewerkt);
public sealed record MetadataDto(bool Aan, string Taal, bool SleutelIngesteld, bool CijferSleutelIngesteld = false,bool SteamSleutelIngesteld=false);
public sealed record MetadataWijziging(bool Aan, string? Taal, string? Sleutel, string? CijferSleutel = null,string? SteamSleutel=null);
public sealed record SteamSleutelStatus(bool Ingesteld);
public sealed record SteamSleutelWijziging(string? Sleutel);
public sealed record MetadataTestVerzoek(string? Sleutel);
public sealed record BlacklistDto(string Url, int Aantal, DateTimeOffset? Bijgewerkt);
public sealed record BlacklistWijziging(string? Url);
public sealed record SabnzbdDto(string Url, bool SleutelIngesteld, bool Aan);
public sealed record DownloadMapDto(string Map, bool EigenMap, string StandaardMap);
public sealed record DownloadMapWijziging(string? Map, bool Wissen = false);
public sealed record ServerUpdatesDto(bool Automatisch, ServerUpdateStatus Status);
public sealed record ServerUpdatesWijziging(bool Automatisch);
public sealed record UpdateVerzoek(string Tag, string Bestand);
public sealed record ServerMappenDto(string? Huidig, string? Boven, string[] Mappen);
public sealed record SabnzbdWijziging(string? Url, string? ApiSleutel, bool SleutelWissen = false, bool? Aan = null);
public sealed record SabnzbdPluginInstellingen(string Url, string ApiSleutel, string Categorie);
public sealed record InfoVerzoek(List<string>? Ids);
public sealed record ArchiefInhoud(IReadOnlyList<RarNaam> Bestanden);
public sealed record SpotExtra(NZBstreamer.Core.Metadata.Persoon[] Regie, NZBstreamer.Core.Metadata.Persoon[] Cast, List<NZBstreamer.Core.Metadata.EigenSpot> Verwant);
public sealed record SpotInfo(string MessageId, NZBstreamer.Core.Metadata.FilmInfo? Info);
public sealed record WachtwoordVerzoek(string? Wachtwoord);
public sealed record BlokkeerVerzoek(string? SpotterId, string? Poster, string? Reden);
public sealed record NzbInfo(string Id, IReadOnlyList<NzbBestandInfo> Bestanden, string? Video, bool Wachtwoord = false)
{
    public static NzbInfo Van(string id, NzbDocument nzb) => new(id,
        nzb.Bestanden.Select(b => new NzbBestandInfo(b.Bestandsnaam, b.TotaleGrootte, b.Segmenten.Count, b.OntbrekendeSegmenten.Count)).ToArray(),
        NzbOpslag.KiesVideo(nzb)?.Bestandsnaam, StreamSessies.WachtwoordUit(nzb) is not null);
}
public sealed record Fouten(Dictionary<string, string> fouten);
public sealed record OnderdeelTelling(int Items,long Bytes);
public sealed record OnderhoudStatus(OnderdeelTelling Spots,NZBstreamer.Core.Spotnet.AfbeeldingCacheInfo Afbeeldingen);
public sealed record OnderhoudWissenVerzoek(IReadOnlyList<string> Onderdelen,string? Bevestiging);
public sealed record OnderhoudWissenAntwoord(IReadOnlyList<string> Gewist,string? Waarschuwing);

internal sealed class TelResponseStream(Stream inner, Action<int>? telLive = null) : Stream
{
    private long bytes;
    public long Bytes => Interlocked.Read(ref bytes);
    public long NeemNieuweBytes() => Interlocked.Exchange(ref bytes, 0);
    public override bool CanRead => inner.CanRead; public override bool CanSeek => inner.CanSeek; public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length; public override long Position { get => inner.Position; set => inner.Position=value; }
    public override void Flush()=>inner.Flush(); public override Task FlushAsync(CancellationToken ct)=>inner.FlushAsync(ct);
    private void Tel(int aantal) { Interlocked.Add(ref bytes, aantal); telLive?.Invoke(aantal); }
    public override void Write(byte[] b,int o,int c){inner.Write(b,o,c);Tel(c);}
    public override void Write(ReadOnlySpan<byte> b){inner.Write(b);Tel(b.Length);}
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> b,CancellationToken ct=default){await inner.WriteAsync(b,ct);Tel(b.Length);}
    public override async Task WriteAsync(byte[] b,int o,int c,CancellationToken ct){await inner.WriteAsync(b.AsMemory(o,c),ct);Tel(c);}
    public override int Read(byte[] b,int o,int c)=>inner.Read(b,o,c); public override int Read(Span<byte>b)=>inner.Read(b);
    public override long Seek(long o,SeekOrigin s)=>inner.Seek(o,s); public override void SetLength(long v)=>inner.SetLength(v);
}

public sealed record VerbindingenDto(string Host, int Poort, bool Ssl, string? Gebruiker, bool WachtwoordIngesteld,
    string Bijnaam,
    int MaxVerbindingen, int SyncVerbindingen, int StreamVerbindingen, int? RetentieJaren)
{
    public static VerbindingenDto Van(VerbindingInstellingen v, bool ww, string bijnaam)
        => new(v.Host, v.Poort, v.Ssl, v.Gebruiker, ww, bijnaam, v.MaxVerbindingen, v.SyncVerbindingen, v.StreamVerbindingen, v.RetentieJaren);
}

/// <summary>Wachtwoord: null = ongewijzigd, "" = wissen.</summary>
public sealed record VerbindingenWijziging(string? Host, int Poort, bool Ssl, string? Gebruiker, string? Wachtwoord,
    int MaxVerbindingen, int SyncVerbindingen, int? RetentieJaren, string? Bijnaam = null)
{
    public VerbindingInstellingen NaarInstellingen()
        => new(Host?.Trim() ?? "", Poort, Ssl, string.IsNullOrWhiteSpace(Gebruiker) ? null : Gebruiker.Trim(), MaxVerbindingen, SyncVerbindingen, RetentieJaren);
    public override string ToString() => $"{Host}:{Poort}";   // nooit het wachtwoord
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Gezondheid))]
[JsonSerializable(typeof(Fouten))]
[JsonSerializable(typeof(VerbindingenDto))]
[JsonSerializable(typeof(VerbindingenWijziging))]
[JsonSerializable(typeof(TestUitslag))]
[JsonSerializable(typeof(NzbInfo))]
[JsonSerializable(typeof(Melding))]
[JsonSerializable(typeof(DownloadStatus))]
[JsonSerializable(typeof(DownloadOverzicht))]
[JsonSerializable(typeof(List<DownloadBestand>))]
[JsonSerializable(typeof(SpotLijst))]
[JsonSerializable(typeof(int[]))]
[JsonSerializable(typeof(SpotAantallen))]
[JsonSerializable(typeof(SerieAantallen))]
[JsonSerializable(typeof(SyncStatus))]
[JsonSerializable(typeof(SpotVolledig))]
[JsonSerializable(typeof(AchtergrondInstellingen))]
[JsonSerializable(typeof(ReleaseVoorkeur))]
[JsonSerializable(typeof(SpotRij))]
[JsonSerializable(typeof(List<Reactie>))]
[JsonSerializable(typeof(List<SnelheidMeting>))]
[JsonSerializable(typeof(List<Blokkade>))]
[JsonSerializable(typeof(BlokkeerVerzoek))]
[JsonSerializable(typeof(WachtwoordVerzoek))]
[JsonSerializable(typeof(WachtwoordInstellingen))]
[JsonSerializable(typeof(List<BekendWachtwoord>))]
[JsonSerializable(typeof(GeenRuimte))]
[JsonSerializable(typeof(MetadataDto))]
[JsonSerializable(typeof(SteamSleutelStatus))]
[JsonSerializable(typeof(SteamSleutelWijziging))]
[JsonSerializable(typeof(NZBstreamer.Core.Metadata.TmdbTitelGegevens))]
[JsonSerializable(typeof(NZBstreamer.Core.Metadata.MdbListCijfers))]
[JsonSerializable(typeof(NZBstreamer.Core.Metadata.SteamSpelInfo))]
[JsonSerializable(typeof(BlacklistDto))]
[JsonSerializable(typeof(BlacklistWijziging))]
[JsonSerializable(typeof(WensMeldingenWijziging))]
[JsonSerializable(typeof(WensMeldingenClient))]
[JsonSerializable(typeof(WensEmailClient))]
[JsonSerializable(typeof(WensTelegramClient))]
[JsonSerializable(typeof(WensMeldingTest))]
[JsonSerializable(typeof(SabnzbdDto))]
[JsonSerializable(typeof(SabnzbdWijziging))]
[JsonSerializable(typeof(SabnzbdPluginInstellingen))]
[JsonSerializable(typeof(NZBstreamer.Core.Downloaden.SabnzbdWachtrij))]
[JsonSerializable(typeof(NZBstreamer.Core.Downloaden.SabnzbdToevoeging))]
[JsonSerializable(typeof(PluginWaarden))]
[JsonSerializable(typeof(PluginInstallatie))]
[JsonSerializable(typeof(MovieHashAntwoord))]
[JsonSerializable(typeof(List<NZBstreamer.Core.Streamen.Ondertitel>))]
[JsonSerializable(typeof(List<OndertitelAanbod>))]
[JsonSerializable(typeof(PluginWachtwoord))]
[JsonSerializable(typeof(AanmeldVerzoek))]
[JsonSerializable(typeof(EersteGebruikerVerzoek))]
[JsonSerializable(typeof(GebruikersStatus))]
[JsonSerializable(typeof(InstallatieStatus))]
[JsonSerializable(typeof(AccountModusWijziging))]
[JsonSerializable(typeof(DownloadMapDto))]
[JsonSerializable(typeof(ServerUpdateStatus))]
[JsonSerializable(typeof(ServerUpdatesDto))]
[JsonSerializable(typeof(ServerUpdatesWijziging))]
[JsonSerializable(typeof(UpdateVerzoek))]
[JsonSerializable(typeof(ServerMappenDto))]
[JsonSerializable(typeof(DownloadMapWijziging))]
[JsonSerializable(typeof(GebruikerAanmaak))]
[JsonSerializable(typeof(GebruikerWijziging))]
[JsonSerializable(typeof(GebruikerInfo))]
[JsonSerializable(typeof(List<GebruikerInfo>))]
[JsonSerializable(typeof(WachtwoordWijziging))]
[JsonSerializable(typeof(GebruikersVoorkeuren))]
[JsonSerializable(typeof(GebruikersVoorkeurenWijziging))]
[JsonSerializable(typeof(PluginGebruikersVoorkeuren))]
[JsonSerializable(typeof(PluginGebruikersVoorkeuren[]))]
[JsonSerializable(typeof(PluginGebruikersVoorkeurWijziging))]
[JsonSerializable(typeof(FilterProfielen))][JsonSerializable(typeof(FilterProfiel))][JsonSerializable(typeof(List<FilterProfiel>))]
[JsonSerializable(typeof(OnderdeelTelling))][JsonSerializable(typeof(OnderhoudStatus))][JsonSerializable(typeof(OnderhoudWissenVerzoek))][JsonSerializable(typeof(OnderhoudWissenAntwoord))]
[JsonSerializable(typeof(ApiSleutelAanmaak))]
[JsonSerializable(typeof(ApiSleutelEenmalig))]
[JsonSerializable(typeof(List<ApiSleutelInfo>))]
[JsonSerializable(typeof(GebruikersExport))]
[JsonSerializable(typeof(GebruikerExport))]
[JsonSerializable(typeof(List<GebruikerExport>))]
[JsonSerializable(typeof(PluginStatusWijziging))]
[JsonSerializable(typeof(KernNzb))]
[JsonSerializable(typeof(KernStreamAdres))]
[JsonSerializable(typeof(PluginActieClient))]
[JsonSerializable(typeof(List<PluginActieClient>))]
[JsonSerializable(typeof(ActieVerzoek))]
[JsonSerializable(typeof(ActieAntwoord))]
[JsonSerializable(typeof(PluginImport))]
[JsonSerializable(typeof(ExportImportVoorbeeld))]
[JsonSerializable(typeof(TestInrichtingImport))]
[JsonSerializable(typeof(TestInrichtingVoorbeeld))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(IReadOnlyList<PluginStatus>))]
[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
[JsonSerializable(typeof(BibliotheekVerzoek))]
[JsonSerializable(typeof(BibliotheekHerstel))]
[JsonSerializable(typeof(BibliotheekInstellingen))]
[JsonSerializable(typeof(NZBstreamer.Core.Bibliotheek.BibliotheekItem))]
[JsonSerializable(typeof(List<NZBstreamer.Core.Bibliotheek.BibliotheekItem>))]
[JsonSerializable(typeof(BeschikbaarheidDto))]
[JsonSerializable(typeof(NZBstreamer.Core.Metadata.FilmInfo))]
[JsonSerializable(typeof(List<VerbruikTotaal>))]
[JsonSerializable(typeof(IReadOnlyList<VerbruikTotaal>))]
[JsonSerializable(typeof(VerbruikPagina))]
[JsonSerializable(typeof(LiveVerbruik))]
[JsonSerializable(typeof(List<VerbruikRegel>))]
[JsonSerializable(typeof(List<LogRegel>))]
[JsonSerializable(typeof(IReadOnlyList<LogRegel>))]
[JsonSerializable(typeof(List<NZBstreamer.Core.Controle.Uitslag>))]
[JsonSerializable(typeof(ControleInstellingen))]
[JsonSerializable(typeof(MeilisearchInstellingenVerzoek))]
[JsonSerializable(typeof(MeilisearchInstellingenStatus))]
[JsonSerializable(typeof(MetadataWijziging))]
[JsonSerializable(typeof(MetadataTestVerzoek))]
[JsonSerializable(typeof(InfoVerzoek))]
[JsonSerializable(typeof(ArchiefInhoud))]
[JsonSerializable(typeof(SpotExtra))]
[JsonSerializable(typeof(List<SpotInfo>))]
[JsonSerializable(typeof(ServerMelding))]
[JsonSerializable(typeof(MeldingenPagina))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, int>))]
[JsonSerializable(typeof(MeldingenWijziging))]
[JsonSerializable(typeof(MeldingenStatusWijziging))]
[JsonSerializable(typeof(MeldingAanmaken))]
[JsonSerializable(typeof(NZBstreamer.Core.Metadata.TmdbTreffer))]
[JsonSerializable(typeof(IReadOnlyList<NZBstreamer.Core.Metadata.TmdbTreffer>))]
[JsonSerializable(typeof(NZBstreamer.Core.Metadata.BioscoopTrailer))]
[JsonSerializable(typeof(IReadOnlyList<NZBstreamer.Core.Metadata.BioscoopTrailer>))]
internal sealed partial class ServerJson : JsonSerializerContext;

public partial class Program;
