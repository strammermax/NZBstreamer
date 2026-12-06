using System.Text.Json.Serialization;
using NZBstreamer.Core.Plugins;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, ServerJson.Default));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(1, PluginJson.Default));

var app = builder.Build();
var data = app.Configuration["Data"] ?? Path.Combine(AppContext.BaseDirectory, "data");

app.MapGet("/api/health", () => new Gezondheid("ok", typeof(Program).Assembly.GetName().Version?.ToString() ?? "0"));
app.MapGet("/api/plugins", () => PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins);

app.Run();

public sealed record Gezondheid(string Status, string Versie);

[JsonSerializable(typeof(Gezondheid))]
internal sealed partial class ServerJson : JsonSerializerContext;

public partial class Program;
