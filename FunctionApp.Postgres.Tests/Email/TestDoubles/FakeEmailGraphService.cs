using Planner.Shared.Email;
using FunctionApp.Postgres.Email;

namespace FunctionApp.Postgres.Tests.Email.TestDoubles;

/// <summary>
/// Postgres-tier-tegenhanger van <c>FunctionApp.Tests/Email/TestDoubles/FakeEmailGraphService.cs</c>
/// (#972 — port van EmailProcessorFunction). Woordelijke kopie.
/// </summary>
internal sealed class FakeEmailGraphService : IEmailGraphService
{
    public List<InkomendBericht> UnreadEmails { get; } = new();
    public List<string> MarkAsReadCalls { get; } = new();
    public List<string> MarkedAsReadIds { get; } = new();
    public List<(string MessageId, string[] Categories)> CategoryUpdates { get; } = new();
    public List<(string Name, string ColorPreset)> EnsuredCategories { get; } = new();
    public List<(string To, string Subject, string Body, string? ConversationId, IReadOnlyList<string>? Bcc, EmailBijlage? Bijlage)> SentReplies { get; } = new();
    public List<(IReadOnlyList<string> Ontvangers, string Subject, string Body, string? AanvragerEmail, string? CoordinatorEmail)> TeamForwardings { get; } = new();

    public string? WebLink { get; set; }
    public Task<string?> HaalWebLinkAsync(string messageId) => Task.FromResult(WebLink);

    public HashSet<string> FailingReadIds { get; } = new();
    public List<string> ReadAttempts { get; } = new();

    public bool ThrowOnSendReply { get; set; }
    public Exception? ExceptionToThrowOnSetCategories { get; set; }

    /// <summary>
    /// Optionele specifieke exception voor <c>SendReplyAsync</c> (#1133). Als gezet, wordt het
    /// bericht eerst aan <see cref="SentReplies"/> toegevoegd ("Graph heeft het geaccepteerd") en
    /// wordt daarna deze exception gegooid — zodat tests het "geaccepteerd, maar antwoord onderweg
    /// verloren"-scenario kunnen simuleren (bijv. een <see cref="TaskCanceledException"/> ná
    /// acceptatie). Heeft voorrang op <see cref="ThrowOnSendReply"/>.
    /// </summary>
    public Exception? ExceptionToThrowOnSendReply { get; set; }

    public Task<int> TelOngelezenInboxBerichtenAsync() => Task.FromResult(UnreadEmails.Count);

    public Task<List<InkomendBericht>> GetUnreadEmailsAsync()
        => Task.FromResult(UnreadEmails.ToList());

    public Task SetCategoriesAsync(string messageId, params string[] categories)
    {
        if (ExceptionToThrowOnSetCategories is not null)
            return Task.FromException(ExceptionToThrowOnSetCategories);

        CategoryUpdates.Add((messageId, categories));
        return Task.CompletedTask;
    }

    public Task EnsureMasterCategoryAsync(string name, string colorPreset)
    {
        EnsuredCategories.Add((name, colorPreset));
        return Task.CompletedTask;
    }

    public Task MarkAsReadAsync(string messageId)
    {
        MarkAsReadCalls.Add(messageId);
        ReadAttempts.Add(messageId);
        if (FailingReadIds.Contains(messageId))
            throw new InvalidOperationException("synthetic Graph failure");
        MarkedAsReadIds.Add(messageId);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Hook die precies op het moment van versturen wordt aangeroepen. Nodig om vast te leggen dát de
    /// verzendintentie al in de database staat vóórdat de mail de deur uit gaat — de volgorde is daar
    /// het hele punt, en die is niet te zien aan de eindtoestand.
    /// </summary>
    public Action? OnSendReply { get; set; }

    public Task SendReplyAsync(string to, string subject, string body, string? conversationId,
        IReadOnlyList<string>? bcc = null, EmailBijlage? bijlage = null)
    {
        OnSendReply?.Invoke();

        if (ExceptionToThrowOnSendReply != null)
        {
            SentReplies.Add((to, subject, body, conversationId, bcc, bijlage));
            throw ExceptionToThrowOnSendReply;
        }

        if (ThrowOnSendReply)
            throw new InvalidOperationException("SendReply simulated failure");

        SentReplies.Add((to, subject, body, conversationId, bcc, bijlage));
        return Task.CompletedTask;
    }

    public Task StuurTeamContactDoorAsync(
        IReadOnlyList<string> ontvangers,
        string subject,
        string body,
        string? aanvragerEmail,
        string? coordinatorEmail)
    {
        TeamForwardings.Add((ontvangers, subject, body, aanvragerEmail, coordinatorEmail));
        return Task.CompletedTask;
    }
}
