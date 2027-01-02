using Microsoft.Extensions.Logging;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Users.Item.SendMail;
using Microsoft.Graph.Users.Item.Outlook.MasterCategories;
using Planner.Shared;
using Planner.Shared.Email;

namespace FunctionApp.Postgres.Email;

/// <summary>
/// Het uitgaande e-mailpad van deze tier (issue 888 vervolg, §43) — oorspronkelijk uitsluitend
/// gebruikt door <c>AdminTeambegeleidingDoorsturen</c>.
///
/// <para>
/// <b>Sinds #972 volledige parity met het SQL Server-origineel.</b> De vijf methoden die bij de
/// inkomende e-mailverwerkingspijplijn horen (<c>GetUnreadEmailsAsync</c>,
/// <c>SetCategoriesAsync</c>, <c>EnsureMasterCategoryAsync</c>, <c>MarkAsReadAsync</c>,
/// <c>SendReplyAsync</c>) ontbraken hier tot die pijplijn — <c>EmailProcessorFunction</c> — zelf
/// werd vertaald: de mailbox werd op deze tier daardoor nooit gepolld sinds de productiecutover
/// van 2026-09-04. Zie <c>FunctionApp.Postgres/Email/EmailProcessorFunction.cs</c>.
/// </para>
/// </summary>
public interface IEmailGraphService : IEmailPollGraph
{
    /// <summary>Haalt maximaal 10 ongelezen emails op uit de inbox van de coördinator-mailbox.</summary>
    Task<List<InkomendBericht>> GetUnreadEmailsAsync();

    /// <summary>De Outlook-link van één bericht; <c>null</c> als Graph er geen geeft. Gooit als het bericht niet (meer) te vinden is.</summary>
    Task<string?> HaalWebLinkAsync(string messageId);

    /// <summary>
    /// Stuurt een vraag over teambegeleiding door naar de begeleider(s).
    /// <c>Reply-To</c> wijst naar de vraagsteller zodat een antwoord rechtstreeks bij hem
    /// terechtkomt; de coördinator gaat in BCC mee.
    /// </summary>
    Task StuurTeamContactDoorAsync(
        IReadOnlyList<string> ontvangers,
        string subject,
        string body,
        string? aanvragerEmail,
        string? coordinatorEmail);
}

/// <summary>
/// Graph-implementatie van <see cref="IEmailGraphService"/> — 1-op-1 dezelfde opbouw als
/// <c>FunctionApp/Email/EmailGraphService.cs</c>, inclusief de AVG-discipline in de logging: wél
/// aantallen, nooit namen of adressen.
/// <para>
/// De HTML-sanitisatie loopt via het gedeelde <see cref="EmailSanitizer"/> (§43) — sanitisatie
/// hoort één implementatie en één testsuite te hebben, dus die is verhuisd naar
/// <c>Planner.Shared</c> in plaats van hier gekopieerd.
/// </para>
/// </summary>
public sealed class EmailGraphService : IEmailGraphService
{
    private readonly GraphServiceClient _graphClient;
    private readonly ILogger<EmailGraphService> _logger;
    private readonly string _mailbox;

    public EmailGraphService(GraphServiceClient graphClient, ILogger<EmailGraphService> logger)
    {
        _graphClient = graphClient;
        _logger = logger;
        _mailbox = Environment.GetEnvironmentVariable("GraphMailbox")
            ?? throw new InvalidOperationException("GraphMailbox environment variable is niet geconfigureerd");
    }

    /// <summary>Alleen inbox-metadata; geen bericht of bericht-ID ophalen vóór de databasepoort.</summary>
    public async Task<int> TelOngelezenInboxBerichtenAsync() =>
        EmailInboxMetadata.LeesOngelezenAantal((await _graphClient.Users[_mailbox].MailFolders["inbox"]
            .GetAsync(config => config.QueryParameters.Select = ["unreadItemCount"]))?.UnreadItemCount);

    public async Task<List<InkomendBericht>> GetUnreadEmailsAsync()
    {
        var resultaat = new List<InkomendBericht>();

        try
        {
            var messages = await _graphClient.Users[_mailbox]
                .MailFolders["inbox"]
                .Messages
                .GetAsync(config =>
                {
                    // #2107: nooit een bericht van vóór de bewaartermijn — de rij die een tweede antwoord tegenhoudt is dan weg.
                    config.QueryParameters.Filter = EmailBewaartermijn.OngelezenFilter(DateTime.UtcNow);
                    config.QueryParameters.Top = 10;
                    config.QueryParameters.Orderby = ["receivedDateTime"];
                    config.QueryParameters.Select = ["id", "conversationId", "from", "subject", "receivedDateTime", "body", "internetMessageHeaders"];
                });

            if (messages?.Value is null)
            {
                _logger.LogInformation("Geen ongelezen emails gevonden in coordinator-mailbox");
                return resultaat;
            }

            foreach (var message in messages.Value)
            {
                try
                {
                    var email = new InkomendBericht
                    {
                        MessageId = message.Id ?? "",
                        ConversationId = message.ConversationId ?? "",
                        Afzender = message.From?.EmailAddress?.Address ?? "",
                        AfzenderNaam = message.From?.EmailAddress?.Name ?? "",
                        Onderwerp = message.Subject ?? "",
                        // .UtcDateTime (niet .DateTime): dat laatste geeft Kind=Unspecified en bij een
                        // niet-nul offset de lokale tijd van die offset. Projectregel: UTC in de DB.
                        OntvangstDatum = message.ReceivedDateTime?.UtcDateTime ?? DateTime.MinValue,
                        Body = EmailSanitizer.StripHtml(message.Body?.Content ?? ""),
                        InternetHeaders = [.. (message.InternetMessageHeaders ?? []).Select(h => new KeyValuePair<string, string>(h.Name ?? "", h.Value ?? ""))]
                    };

                    resultaat.Add(email);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Fout bij verwerken van email {MessageId}, wordt overgeslagen",
                        message.Id);
                }
            }

            _logger.LogInformation("{Aantal} ongelezen email(s) opgehaald uit coordinator-mailbox",
                resultaat.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fout bij ophalen van ongelezen emails uit coordinator-mailbox");
            throw;
        }

        return resultaat;
    }

    public Task SetCategoriesAsync(string messageId, params string[] categories)
        => SportlinkFunction.Email.GraphMailboxMutations.SetCategoriesAsync(
            _graphClient, _logger, _mailbox, messageId, categories);

    // Per categorienaam onthouden — met één gedeelde vlag zou de tweede categorie
    // (bijv. 'Handmatige planning') nooit worden aangemaakt.
    private readonly HashSet<string> _masterCategoriesEnsured = new(StringComparer.OrdinalIgnoreCase);

    public async Task EnsureMasterCategoryAsync(string name, string colorPreset)
    {
        if (_masterCategoriesEnsured.Contains(name)) return;

        try
        {
            var existing = await _graphClient.Users[_mailbox]
                .Outlook
                .MasterCategories
                .GetAsync();

            if (existing?.Value?.Any(c => string.Equals(c.DisplayName, name, StringComparison.OrdinalIgnoreCase)) == true)
            {
                _masterCategoriesEnsured.Add(name);
                return;
            }

            await _graphClient.Users[_mailbox]
                .Outlook
                .MasterCategories
                .PostAsync(new OutlookCategory
                {
                    DisplayName = name,
                    Color = ParseCategoryColor(colorPreset)
                });

            _logger.LogInformation("Master-categorie '{Naam}' aangemaakt met kleur {Kleur}", name, colorPreset);
            _masterCategoriesEnsured.Add(name);
        }
        catch (Exception ex)
        {
            // Master-categorie aanmaken kan falen door rechten; categorie op bericht zelf werkt
            // dan nog steeds, alleen zonder gedefinieerde kleur in Outlook.
            _logger.LogWarning(ex, "Kon master-categorie '{Naam}' niet borgen — categorie op bericht werkt wel", name);
            _masterCategoriesEnsured.Add(name);
        }
    }

    private static CategoryColor ParseCategoryColor(string preset)
    {
        return Enum.TryParse<CategoryColor>(preset, ignoreCase: true, out var color)
            ? color
            : CategoryColor.Preset0;
    }

    /// <summary>Alleen de <c>webLink</c> van het bericht, op aanvraag van een beheerder; wordt niet opgeslagen (#2107).</summary>
    public Task<string?> HaalWebLinkAsync(string messageId)
        => SportlinkFunction.Email.GraphMailboxMutations.HaalWebLinkAsync(_graphClient, _mailbox, messageId);

    public Task MarkAsReadAsync(string messageId)
        => SportlinkFunction.Email.GraphMailboxMutations.MarkAsReadAsync(
            _graphClient, _logger, _mailbox, messageId);

    /// <param name="bcc">Optionele BCC-adressen. Op deze tier altijd null in de praktijk — zie
    /// <see cref="EmailBijlage"/>'s klassekop.</param>
    /// <param name="bijlage">Optionele bijlage. Op deze tier altijd null in de praktijk.</param>
    public async Task SendReplyAsync(string to, string subject, string body, string? conversationId,
        IReadOnlyList<string>? bcc = null, EmailBijlage? bijlage = null)
    {
        try
        {
            var message = new Message
            {
                Subject = subject,
                Body = new ItemBody
                {
                    ContentType = BodyType.Text,
                    Content = body
                },
                ToRecipients =
                [
                    new Recipient
                    {
                        EmailAddress = new EmailAddress { Address = to }
                    }
                ]
            ,
                InternetMessageHeaders = UitgaandeHeaders()
            };

            if (!string.IsNullOrEmpty(conversationId))
            {
                message.ConversationId = conversationId;
            }

            if (bcc is { Count: > 0 })
            {
                message.BccRecipients = bcc
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => new Recipient { EmailAddress = new EmailAddress { Address = a } })
                    .ToList();
            }

            if (bijlage != null)
            {
                message.Attachments =
                [
                    new FileAttachment
                    {
                        OdataType = "#microsoft.graph.fileAttachment",
                        Name = bijlage.Bestandsnaam,
                        ContentType = bijlage.ContentType,
                        ContentBytes = bijlage.Inhoud
                    }
                ];
            }

            await _graphClient.Users[_mailbox]
                .SendMail
                .PostAsync(new SendMailPostRequestBody
                {
                    Message = message
                });

            _logger.LogInformation("Antwoord verstuurd (ontvanger en onderwerp niet gelogd — AVG #210)");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fout bij versturen van antwoord (ontvanger en onderwerp niet gelogd — AVG #210)");
            throw; // aanroeper bepaalt over status — niet stil doorgaan
        }
    }

    public async Task StuurTeamContactDoorAsync(
        IReadOnlyList<string> ontvangers, string subject, string body,
        string? aanvragerEmail, string? coordinatorEmail)
    {
        try
        {
            var message = new Message
            {
                Subject = subject,
                Body = new ItemBody
                {
                    ContentType = BodyType.Html,
                    Content = EmailSanitizer.BouwVeiligeHtmlBody(body)
                },
                ToRecipients = [.. ontvangers.Select(o => new Recipient { EmailAddress = new EmailAddress { Address = o } })]
            ,
                InternetMessageHeaders = UitgaandeHeaders()
            };

            if (!string.IsNullOrEmpty(aanvragerEmail))
                message.ReplyTo = [new Recipient { EmailAddress = new EmailAddress { Address = aanvragerEmail } }];

            if (!string.IsNullOrEmpty(coordinatorEmail))
                message.BccRecipients = [new Recipient { EmailAddress = new EmailAddress { Address = coordinatorEmail } }];

            await _graphClient.Users[_mailbox]
                .SendMail
                .PostAsync(new SendMailPostRequestBody { Message = message });

            _logger.LogInformation(
                "Teambegeleiding-vraag doorgestuurd naar {Aantal} ontvanger(s) (AVG: geen namen/emailadressen gelogd)",
                ontvangers.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fout bij doorsturen teambegeleiding-vraag (AVG: geen adressen gelogd)");
            throw;
        }
    }

    /// <summary>Elke uitgaande mail van de pijplijn onderdrukt automatische antwoorden van de ontvanger (afwezigheidsmeldingen).</summary>
    private static List<InternetMessageHeader> UitgaandeHeaders() => [.. AutomatischeAfzenderHerkenning.UitgaandeHeaders.Select(h => new InternetMessageHeader { Name = h.Key, Value = h.Value })];
}
