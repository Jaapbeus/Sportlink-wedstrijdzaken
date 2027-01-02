using Microsoft.Extensions.Logging;
using Planner.Shared.Email.Trace;
using Planner.Shared.Email;
using SportlinkFunction.Email;

namespace FunctionApp.Tests.Email.TestDoubles;

internal sealed class FakeEmailPersistenceRepository : IEmailPersistenceRepository
{
    public HashSet<string> ExcludedAddressesToReturn { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? LastExcludedClubCode { get; private set; }

    public (string ConversationId, string ClubCode)? LastDetecteerCall { get; private set; }

    public (bool IsReply, int? OrigineleVerwerkingId, string? OrigineelType, string? OriginaleSamenvatting)
        DetecteerResult { get; set; }

    public (
        int OrigineleVerwerkingId,
        int CorrectionVerwerkingId,
        string OrigineelType,
        string? AfgeleidType,
        string? OriginaleSamenvatting,
        string? CorrectieSamenvatting,
        string ClubCode)? LastCorrectieCall { get; private set; }

    public Task<HashSet<string>> GetExcludedEmailAddressesAsync(string clubCode)
    {
        LastExcludedClubCode = clubCode;
        return Task.FromResult(new HashSet<string>(ExcludedAddressesToReturn, StringComparer.OrdinalIgnoreCase));
    }

    public Task<(bool IsReply, int? OrigineleVerwerkingId, string? OrigineelType, string? OriginaleSamenvatting)>
        DetecteerReplyOpOnsAntwoordAsync(string conversationId, string clubCode, ILogger log)
    {
        LastDetecteerCall = (conversationId, clubCode);
        return Task.FromResult(DetecteerResult);
    }

    public int VerzondenAntwoordenInConversatie { get; set; }

    public Task<int> TelVerzondenAntwoordenInConversatieAsync(string conversationId, string clubCode)
        => Task.FromResult(VerzondenAntwoordenInConversatie);

    public Task InsertClassificatieCorrectieAsync(
        int origineleVerwerkingId,
        int correctionVerwerkingId,
        string origineelType,
        string? afgeleidType,
        string? originaleSamenvatting,
        string? correctieSamenvatting,
        string clubCode)
    {
        LastCorrectieCall = (
            origineleVerwerkingId,
            correctionVerwerkingId,
            origineelType,
            afgeleidType,
            originaleSamenvatting,
            correctieSamenvatting,
            clubCode);
        return Task.CompletedTask;
    }

    public string? LastStandMessageId { get; private set; }

    public EmailVerwerkingStand? StandToReturn { get; set; }

    public Task<EmailVerwerkingStand?> HaalVerwerkingStandOpAsync(string messageId)
    {
        LastStandMessageId = messageId;
        return Task.FromResult(StandToReturn);
    }

    public Task<int> InsertEmailVerwerkingAsync(InkomendBericht email) => throw new NotImplementedException();

    public Task<bool> VerhoogPogingenAsync(int verwerkingId, int gelezenPogingen, string gelezenStatus) => throw new NotImplementedException();

    public Task UpdateVoorgesteldAntwoordAsync(int verwerkingId, string antwoordEmail) => throw new NotImplementedException();

    public Task UpdateStatusAsync(int verwerkingId, EmailStatus status, string? geextraheerdeData) => throw new NotImplementedException();

    public Task UpdatePlannerResponseAsync(int verwerkingId, string plannerResponseJson) => throw new NotImplementedException();

    public Task UpdateAntwoordVerstuurdAsync(int verwerkingId, string verstuurdNaar, string antwoordEmail) => throw new NotImplementedException();

    public Task MarkeerVerzendPogingAsync(int verwerkingId) => throw new NotImplementedException();

    public Task WisVerzendPogingAsync(int verwerkingId) => throw new NotImplementedException();

    public Task UpdateFoutAsync(int verwerkingId, string foutMelding) => throw new NotImplementedException();

    public Task UpdateReplyStatusAsync(int verwerkingId, bool isReply, int replyOpVerwerkingId) => throw new NotImplementedException();

    public List<(AfgevallenBericht Bericht, string ClubCode)> Afgevallen { get; } = new();

    /// <summary>Id dat de registratie teruggeeft; <c>null</c> = niets geschreven (rij al afgerond).</summary>
    public int? AfgevallenId { get; set; } = 7;

    public Task<int?> RegistreerAfgevallenAsync(AfgevallenBericht bericht, string clubCode, string appVersie)
    {
        Afgevallen.Add((bericht, clubCode));
        return Task.FromResult(AfgevallenId);
    }

    public List<EmailTraceRecord> Traces { get; } = new();

    public Task UpsertTraceAsync(EmailTraceRecord record)
    {
        Traces.Add(record);
        return Task.CompletedTask;
    }

    public Task<List<ClassificatieCorrectieVoorbeeld>> HaalLeermomentVoorbeeldenOpAsync(string clubCode, ILogger log)
        => throw new NotImplementedException();

    public Task InsertTeambegeleidingDoorsturenAuditAsync(
        string teamNaam, string aanvragerEmail, string ontvangersRegel, string clubCode)
        => throw new NotImplementedException();
}
