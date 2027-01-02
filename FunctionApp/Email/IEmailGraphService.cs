using Planner.Shared.Email;

namespace SportlinkFunction.Email;

/// <summary>
/// Abstraheert Graph-operaties voor emailverwerking.
/// </summary>
public interface IEmailGraphService : IEmailPollGraph
{
    Task<List<InkomendBericht>> GetUnreadEmailsAsync();

    /// <summary>De Outlook-link van één bericht; <c>null</c> als Graph er geen geeft. Gooit als het bericht niet (meer) te vinden is.</summary>
    Task<string?> HaalWebLinkAsync(string messageId);
    Task StuurTeamContactDoorAsync(
        IReadOnlyList<string> ontvangers,
        string subject,
        string body,
        string? aanvragerEmail,
        string? coordinatorEmail);
}
