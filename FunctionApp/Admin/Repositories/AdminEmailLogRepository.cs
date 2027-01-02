using Microsoft.Data.SqlClient;

namespace SportlinkFunction.Admin;

// AVG (#2107, besluit eigenaar): de beheerder ziet afzender, ontvangers en onderwerp volledig, en per regel
// ook de inhoud. De lijst zelf bevat nooit een berichttekst. Alles verdwijnt na 30 dagen.
// Postgres-tegenhanger: FunctionApp.Postgres/Admin/Repositories/AdminEmailLogRepository.cs.
internal static class AdminEmailLogRepository
{
    // HeeftTrace (#1568): alleen een vlag, de trace zelf haalt de GUI op per regel.
    private const string LijstKolommen = @"v.[Id], v.[MessageId], v.[ConversationId], v.[Afzender], v.[Onderwerp],
        v.[OntvangstDatum], v.[VerzoekType], v.[Status], v.[VerstuurdNaar], v.[FoutMelding],
        v.[mta_inserted], v.[mta_modified],
        CAST(CASE WHEN EXISTS (SELECT 1 FROM [planner].[EmailTrace] t
                               WHERE t.[VerwerkingId] = v.[Id] AND t.[ClubCode] = v.[ClubCode])
                  THEN 1 ELSE 0 END AS BIT) AS [HeeftTrace]";

    private const string DetailKolommen = LijstKolommen + @",
        v.[EmailBody], v.[AntwoordEmail], v.[GeextraheerdeData], v.[PlannerResponse], v.[Pogingen],
        v.[IsBeantwoord], v.[VerzendPogingOpUtc], v.[IsReplyOpOnsAntwoord], v.[ReplyOpVerwerkingId]";

    internal static async Task<Dictionary<string, int>> GetStatusCountsAsync(
        string clubCode, DateTime? vanaf, DateTime? tot, string? statusFilter, string cs)
    {
        var sql = "SELECT v.[Status], CAST(COUNT(1) AS INT) AS [Aantal] FROM [planner].[EmailVerwerking] v" +
                  global::Planner.Endpoints.Admin.EmailLogStatusCountsCore.BuildWhere("v.[ClubCode]", "v.[OntvangstDatum]", vanaf, tot, statusFilter) +
                  " GROUP BY v.[Status]";
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        return await global::Planner.Endpoints.Admin.EmailLogStatusCountsCore.ReadAsync(conn, sql, clubCode, vanaf, tot, statusFilter);
    }

    internal static async Task<List<Dictionary<string, object?>>> GetAsync(
        string clubCode, DateTime? vanaf, DateTime? tot, string? statusFilter, int limit, string cs)
    {
        var sql = $"SELECT TOP (@Limit) {LijstKolommen} FROM [planner].[EmailVerwerking] v WHERE v.[ClubCode] = @Cc";
        if (vanaf.HasValue) sql += " AND v.[OntvangstDatum] >= @Vanaf";
        if (tot.HasValue)   sql += " AND v.[OntvangstDatum] < @Tot";
        if (!string.IsNullOrWhiteSpace(statusFilter)) sql += " AND v.[Status] = @Status";
        sql += " ORDER BY v.[OntvangstDatum] DESC";

        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Limit", limit);
        cmd.Parameters.AddWithValue("@Cc",    clubCode);
        if (vanaf.HasValue)   cmd.Parameters.AddWithValue("@Vanaf",  vanaf.Value);
        if (tot.HasValue)     cmd.Parameters.AddWithValue("@Tot",    tot.Value);
        if (!string.IsNullOrWhiteSpace(statusFilter))
            cmd.Parameters.AddWithValue("@Status", statusFilter);

        using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Dictionary<string, object?>>();
        while (await r.ReadAsync())
            list.Add(AdminRepositoryHelpers.LeesAlleKolommenMetUtcDatums(r));
        return list;
    }

    /// <summary>Eén verwerking van deze club met inhoud, of <c>null</c>.</summary>
    internal static async Task<Dictionary<string, object?>?> GetDetailAsync(string clubCode, int id, string cs)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand(
            $"SELECT {DetailKolommen} FROM [planner].[EmailVerwerking] v WHERE v.[Id] = @Id AND v.[ClubCode] = @Cc", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@Cc", clubCode);
        using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? AdminRepositoryHelpers.LeesAlleKolommenMetUtcDatums(r) : null;
    }

    /// <summary>Het Graph-bericht-id van één verwerking van deze club, of <c>null</c>.</summary>
    internal static async Task<string?> GetMessageIdAsync(string clubCode, int id, string cs)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand(
            "SELECT [MessageId] FROM [planner].[EmailVerwerking] WHERE [Id] = @Id AND [ClubCode] = @Cc", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@Cc", clubCode);
        return await cmd.ExecuteScalarAsync() as string;
    }
}
