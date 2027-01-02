using System.Data.Common;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Planner.Shared.Email.Trace;

namespace Planner.Shared.Email;

/// <summary>
/// Waarom een bericht in de eerste fase van de e-mailverwerker afviel (#2107). De naam is tegelijk het
/// <c>VerzoekType</c> van de rij in <c>planner.EmailVerwerking</c>. Berichten van de eigen mailbox worden
/// niet geregistreerd en hebben daarom geen waarde.
/// </summary>
public enum AfvalReden
{
    /// <summary>De AI-classificatie vond het bericht buiten scope.</summary>
    BuitenScope,

    /// <summary>Automatisch verzonden bericht (afwezigheidsmelding, bezorgrapport, bulkmail).</summary>
    AutomatischeAfzender,

    /// <summary>De afzender staat op de uitsluitingslijst.</summary>
    UitgeslotenAdres
}

/// <summary>
/// De gegevens van een afgevallen bericht zoals beide tiers ze opslaan (#2107): status
/// <see cref="EmailStatus.BuitenScope"/>, <c>Pogingen = 0</c> (nooit verwerkt) en een korte trace met een vaste reden.
/// </summary>
public sealed record AfgevallenBericht(
    string MessageId, string? ConversationId, string Afzender, string Onderwerp, DateTime OntvangstDatum,
    string? Body, AfvalReden Reden, string? ClassificatieJson, BeslissingsTrace Trace)
{
    /// <summary>Vaste reden in de trace bij een uitgesloten adres (staat op de allowlist van de trace-opslag).</summary>
    public const string UitgeslotenAdresTekst = "Afzender staat op de uitsluitingslijst: geen automatisch antwoord";

    // Kolombreedtes van planner.EmailVerwerking; afkappen zodat de registratie er niet op kan stuklopen.
    private const int MaxAfzender = 200;
    private const int MaxOnderwerp = 500;

    public string VerzoekType => Reden.ToString();

    public static AfgevallenBericht Van(
        InkomendBerichtBasis bericht, string? conversationId, string? body,
        AfvalReden reden, BerichtClassificatie? classificatie)
        => new(
            bericht.MessageId, conversationId,
            Kap(bericht.Afzender, MaxAfzender), Kap(bericht.Onderwerp, MaxOnderwerp),
            bericht.OntvangstDatum, body, reden,
            classificatie is null ? null : JsonConvert.SerializeObject(classificatie),
            BouwTrace(reden, classificatie));

    private static string Kap(string? waarde, int max)
        => waarde is null ? "" : waarde.Length <= max ? waarde : waarde[..max];

    private static BeslissingsTrace BouwTrace(AfvalReden reden, BerichtClassificatie? classificatie)
    {
        var tekst = reden switch
        {
            AfvalReden.AutomatischeAfzender => AutomatischeAfzenderHerkenning.Reden,
            AfvalReden.UitgeslotenAdres => UitgeslotenAdresTekst,
            _ => EmailTraceOpslag.BuitenScopeReden
        };
        if (classificatie is not null)
            return EmailTraceOpslag.BouwKorteTrace(
                classificatie.Type.ToString(), classificatie.TeamNaam, classificatie.Tegenstander,
                classificatie.GetAlleDatums().Count, classificatie.AanvangsTijd, tekst);

        // Zonder AI-aanroep is er geen classificatiestap: alleen waarom het bericht niet verder ging.
        return new TraceBuilder()
            .Voeg(TraceCodes.Tak, "Gekozen verwerkingstak", "Niet verwerkt door de planner", ZekerheidsNiveau.Zeker,
                new[] { new KeyValuePair<string, string?>("reden", tekst) })
            .Bouw();
    }
}

/// <summary>Registreren van afgevallen berichten is best effort: een fout stopt nooit de verwerking, het labelen of het als gelezen markeren.</summary>
public static class AfgevallenRegistratie
{
    /// <summary>
    /// Schrijft rij en korte trace in één transactie: een hervattende verwerking wacht op het rijslot, dus haar
    /// volledige trace komt altijd later. Mislukt alleen de trace, dan blijft de rij bestaan en gaat de fout door.
    /// </summary>
    /// <returns>Het verwerkings-id als er geschreven is, anders <c>null</c>.</returns>
    public static async Task<int?> MetTraceAsync(
        DbConnection verbinding, Func<DbTransaction, Task<int?>> schrijfRijAsync, Func<DbTransaction, int, Task> schrijfTraceAsync)
    {
        await using var transactie = await verbinding.BeginTransactionAsync();
        var id = await schrijfRijAsync(transactie);
        if (id is not int verwerkingId)
            return null;

        await transactie.SaveAsync("trace");
        try
        {
            await schrijfTraceAsync(transactie, verwerkingId);
        }
        catch
        {
            await transactie.RollbackAsync("trace");
            await transactie.CommitAsync();
            throw;
        }

        await transactie.CommitAsync();
        return id;
    }

    public static async Task VeiligAsync(Func<Task> registreer, string messageId, ILogger log)
    {
        try
        {
            await registreer();
        }
        catch (Exception ex)
        {
            // Alleen id en fouttype: de melding van een provider kan afzender, onderwerp of inhoud bevatten (AVG).
            log.LogWarning("Registratie van afgevallen bericht {MessageId} mislukt ({Fouttype})", messageId, ex.GetType().Name);
        }
    }
}
