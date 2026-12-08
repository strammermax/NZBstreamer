using System.Net;
using System.Net.Mail;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Server;

public interface IWensMeldingenVerzender
{
    Task<bool> VerstuurAsync(string kanaal,string titel,string tekst,CancellationToken ct);
}

public sealed class WensMeldingenVerzender(InstellingenOpslag opslag, ILogger<WensMeldingenVerzender> logger) : IWensMeldingenVerzender
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<bool> VerstuurAsync(string kanaal, string titel, string tekst, CancellationToken ct)
    {
        var config = opslag.LeesInstellingen().WensMeldingenOfStandaard;
        var geheimen = opslag.LeesGeheimen();
        try
        {
            if (kanaal == "email" && config.EmailAan && !string.IsNullOrWhiteSpace(config.Host) &&
                MailAddress.TryCreate(config.Afzender, out var afzender) && MailAddress.TryCreate(config.Geadresseerde, out var ontvanger))
            {
                using var mail = new MailMessage(afzender, ontvanger) { Subject = titel, Body = tekst };
                using var smtp = new SmtpClient(config.Host, Math.Clamp(config.Poort, 1, 65535)) { EnableSsl = config.Tls };
                if (!string.IsNullOrWhiteSpace(config.Gebruiker)) smtp.Credentials = new NetworkCredential(config.Gebruiker, geheimen.SmtpWachtwoord ?? "");
                await smtp.SendMailAsync(mail, ct);
                return true;
            }
            if (kanaal == "telegram" && config.TelegramAan && !string.IsNullOrWhiteSpace(geheimen.TelegramBotToken) && !string.IsNullOrWhiteSpace(geheimen.TelegramChatId))
            {
                var inhoud = new FormUrlEncodedContent(new Dictionary<string, string> { ["chat_id"] = geheimen.TelegramChatId, ["text"] = $"{titel}\n{tekst}" });
                using var antwoord = await Http.PostAsync($"https://api.telegram.org/bot{geheimen.TelegramBotToken}/sendMessage", inhoud, ct);
                return antwoord.IsSuccessStatusCode;
            }
            return false;
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning("Wensmelding via {Kanaal} is niet afgeleverd ({Fouttype}).", kanaal, e.GetType().Name);
            return false;
        }
    }
}
