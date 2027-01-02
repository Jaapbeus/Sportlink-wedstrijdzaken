using Microsoft.Extensions.Logging;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Planner.Shared.Email;

namespace SportlinkFunction.Email;

/// <summary>Graph-specifieke mailboxmutaties, met dezelfde foutgrens voor beide hosts.</summary>
internal static class GraphMailboxMutations
{
    public static async Task SetCategoriesAsync(GraphServiceClient client, ILogger logger,
        string mailbox, string messageId, string[] categories)
    {
        try
        {
            await client.Users[mailbox].Messages[messageId]
                .PatchAsync(new Message { Categories = categories.ToList() });

            logger.LogInformation("Email {MessageId} gemarkeerd met categorie(en) {Categorieen}",
                messageId, string.Join(", ", categories));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fout bij zetten van categorie op email {MessageId}", messageId);
            throw;
        }
    }

    /// <summary>
    /// De 10 oudste ongelezen berichten uit de inbox, vertaald met <paramref name="vertaal"/>. Een bericht dat niet
    /// te vertalen is wordt overgeslagen; een Graph-fout gaat door naar de aanroeper, zodat een storing nooit op
    /// een lege inbox lijkt.
    /// </summary>
    public static async Task<List<T>> HaalOngelezenAsync<T>(GraphServiceClient client, ILogger logger,
        string mailbox, Func<Message, T> vertaal)
    {
        var resultaat = new List<T>();
        try
        {
            var messages = await client.Users[mailbox].MailFolders["inbox"].Messages.GetAsync(config =>
            {
                // #2107: nooit een bericht van vóór de bewaartermijn — de rij die een tweede antwoord tegenhoudt is dan weg.
                config.QueryParameters.Filter = EmailBewaartermijn.OngelezenFilter(DateTime.UtcNow);
                config.QueryParameters.Top = 10;
                config.QueryParameters.Orderby = ["receivedDateTime"];
                config.QueryParameters.Select = ["id", "conversationId", "from", "subject", "receivedDateTime", "body", "internetMessageHeaders"];
            });

            if (messages?.Value is null)
            {
                logger.LogInformation("Geen ongelezen emails gevonden in coordinator-mailbox");
                return resultaat;
            }

            foreach (var message in messages.Value)
            {
                try
                {
                    resultaat.Add(vertaal(message));
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Fout bij verwerken van email {MessageId}, wordt overgeslagen", message.Id);
                }
            }

            logger.LogInformation("{Aantal} ongelezen email(s) opgehaald uit coordinator-mailbox", resultaat.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fout bij ophalen van ongelezen emails uit coordinator-mailbox");
            throw;
        }

        return resultaat;
    }

    /// <summary>Leest uitsluitend <c>webLink</c>; logt niets, de aanroeper meldt een fout met alleen het type.</summary>
    public static async Task<string?> HaalWebLinkAsync(GraphServiceClient client, string mailbox, string messageId)
        => (await client.Users[mailbox].Messages[messageId]
            .GetAsync(config => config.QueryParameters.Select = ["webLink"]))?.WebLink;

    public static async Task MarkAsReadAsync(GraphServiceClient client, ILogger logger,
        string mailbox, string messageId)
    {
        try
        {
            await client.Users[mailbox].Messages[messageId]
                .PatchAsync(new Message { IsRead = true });

            logger.LogInformation("Email {MessageId} gemarkeerd als gelezen", messageId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fout bij markeren van email {MessageId} als gelezen", messageId);
            throw;
        }
    }
}
