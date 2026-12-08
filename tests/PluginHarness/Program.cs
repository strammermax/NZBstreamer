using NZBstreamer.PluginSdk;

var kern = new Kern();
Directory.CreateDirectory(kern.DataMap);
await File.WriteAllTextAsync(Path.Combine(kern.DataMap, "token-test.txt"), Environment.GetEnvironmentVariable("NZBSTREAMER_TOKEN") ?? "");
var app = Plugin.Bouwer(args).Build().MetHealth();
app.MapGet("/identiteit", (HttpContext ctx) => Results.Ok(new { gebruikerId = ctx.Request.Headers["X-NZB-Gebruiker-Id"].FirstOrDefault() }));
app.MapGebeurtenis(async (_, _, ct) =>
{
    await File.WriteAllTextAsync(Path.Combine(kern.DataMap, "event-ontvangen.txt"), "ok", ct);
    await Task.Delay(TimeSpan.FromSeconds(8), ct);
});
app.MapActie("gebruiker", (_, _) => Task.FromResult("uitgevoerd"));
app.MapActie("beheerder", (_, _) => Task.FromResult("uitgevoerd"));
app.Run();
