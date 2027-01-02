using Npgsql;

namespace FunctionApp.Postgres.Admin;

/// <summary>
/// Postgres-tier-tegenhanger van <c>FunctionApp/Admin/Repositories/AdminEmailLogRepository.cs</c>
/// (#887). Vertaling: <c>[planner].[EmailVerwerking]</c> → <c>planner.emailverwerking</c>,
/// <c>TOP (@Limit)</c> → <c>LIMIT @limit</c>, gequote PascalCase-aliassen (#855). Geen
/// <c>DateTime.SpecifyKind</c> nodig — Npgsql geeft <c>TIMESTAMPTZ</c> al terug met <c>Kind=Utc</c>.
/// <para>
/// AVG (#2107, besluit eigenaar): de beheerder ziet afzender, ontvangers en onderwerp volledig, en per regel
/// ook de inhoud. De lijst zelf bevat nooit een berichttekst. Alles verdwijnt na 30 dagen.
/// </para>
/// </summary>
internal static class AdminEmailLogRepository
{
    private const string LijstKolommen = @"v.id AS ""Id"", v.messageid AS ""MessageId"", v.conversationid AS ""ConversationId"",
        v.afzender AS ""Afzender"", v.onderwerp AS ""Onderwerp"",
        v.ontvangstdatum AS ""OntvangstDatum"", v.verzoektype AS ""VerzoekType"",
        v.status AS ""Status"", v.verstuurdnaar AS ""VerstuurdNaar"", v.foutmelding AS ""FoutMelding"",
        v.mta_inserted, v.mta_modified,
        EXISTS (SELECT 1 FROM planner.emailtrace t
                WHERE t.verwerkingid = v.id AND t.clubcode = v.clubcode) AS ""HeeftTrace""";

    private const string DetailKolommen = LijstKolommen + @",
        v.emailbody AS ""EmailBody"", v.antwoordemail AS ""AntwoordEmail"",
        v.geextraheerdedata AS ""GeextraheerdeData"", v.plannerresponse AS ""PlannerResponse"",
        v.pogingen AS ""Pogingen"", v.isbeantwoord AS ""IsBeantwoord"",
        v.verzendpogingoputc AS ""VerzendPogingOpUtc"", v.isreplyoponsantwoord AS ""IsReplyOpOnsAntwoord"",
        v.replyopverwerkingid AS ""ReplyOpVerwerkingId""";

    internal static async Task<Dictionary<string, int>> GetStatusCountsAsync(
        string clubCode, DateTime? vanaf, DateTime? tot, string? statusFilter, string cs)
    {
        var sql = "SELECT status, COUNT(*)::int FROM planner.emailverwerking" +
                  global::Planner.Endpoints.Admin.EmailLogStatusCountsCore.BuildWhere("clubcode", "ontvangstdatum", vanaf, tot, statusFilter) +
                  " GROUP BY status";
        await using var conn = new NpgsqlConnection(cs);
        return await global::Planner.Endpoints.Admin.EmailLogStatusCountsCore.ReadAsync(conn, sql, clubCode, vanaf, tot, statusFilter);
    }

    internal static async Task<List<Dictionary<string, object?>>> GetAsync(
        string clubCode, DateTime? vanaf, DateTime? tot, string? statusFilter, int limit, string cs)
    {
        var sql = $"SELECT {LijstKolommen} FROM planner.emailverwerking v WHERE v.clubcode = @cc";
        if (vanaf.HasValue) sql += " AND v.ontvangstdatum >= @vanaf";
        if (tot.HasValue)   sql += " AND v.ontvangstdatum < @tot";
        if (!string.IsNullOrWhiteSpace(statusFilter)) sql += " AND v.status = @status";
        sql += " ORDER BY v.ontvangstdatum DESC LIMIT @limit";

        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("limit", limit);
        cmd.Parameters.AddWithValue("cc", clubCode);
        if (vanaf.HasValue) cmd.Parameters.AddWithValue("vanaf", vanaf.Value);
        if (tot.HasValue)   cmd.Parameters.AddWithValue("tot", tot.Value);
        if (!string.IsNullOrWhiteSpace(statusFilter))
            cmd.Parameters.AddWithValue("status", statusFilter);

        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Dictionary<string, object?>>();
        while (await r.ReadAsync())
            list.Add(RepositoryRijMapper.LeesRij(r));
        return list;
    }

    /// <summary>Eén verwerking van deze club met inhoud, of <c>null</c>.</summary>
    internal static async Task<Dictionary<string, object?>?> GetDetailAsync(string clubCode, int id, string cs)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            $"SELECT {DetailKolommen} FROM planner.emailverwerking v WHERE v.id = @id AND v.clubcode = @cc", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("cc", clubCode);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? RepositoryRijMapper.LeesRij(r) : null;
    }

    /// <summary>Het Graph-bericht-id van één verwerking van deze club, of <c>null</c>.</summary>
    internal static async Task<string?> GetMessageIdAsync(string clubCode, int id, string cs)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT messageid FROM planner.emailverwerking WHERE id = @id AND clubcode = @cc", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("cc", clubCode);
        return await cmd.ExecuteScalarAsync() as string;
    }
}
