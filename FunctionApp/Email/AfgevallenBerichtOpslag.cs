using Microsoft.Data.SqlClient;
using Planner.Shared.Email;

namespace SportlinkFunction.Email;

/// <summary>
/// Legt in fase 1 afgevallen berichten vast in <c>planner.EmailVerwerking</c> (#2107).
/// Postgres-tegenhanger: <c>FunctionApp.Postgres/Email/AfgevallenBerichtOpslag.cs</c>.
/// </summary>
internal static class AfgevallenBerichtOpslag
{
    // Idempotent op MessageId. Een beantwoorde, (mogelijk) verstuurde of afgeronde rij wordt nooit overschreven,
    // en mta_inserted blijft staan zodat de bewaartermijn niet opschuift.
    private const string UpsertSql = @"
        DECLARE @Geschreven TABLE ([Id] INT);

        UPDATE [planner].[EmailVerwerking]
        SET [Status] = 'BuitenScope', [VerzoekType] = @VerzoekType,
            [GeextraheerdeData] = COALESCE(@Data, [GeextraheerdeData]), [mta_modified] = GETUTCDATE()
        OUTPUT inserted.[Id] INTO @Geschreven
        WHERE [MessageId] = @MessageId AND [ClubCode] = @ClubCode
          AND [IsBeantwoord] = 0 AND [VerstuurdNaar] IS NULL AND [VerzendPogingOpUtc] IS NULL
          AND [Status] NOT IN ('AntwoordVerstuurd', 'GeenAntwoordNodig', 'BuitenScope');

        INSERT INTO [planner].[EmailVerwerking]
            ([MessageId], [ConversationId], [Afzender], [Onderwerp], [OntvangstDatum], [EmailBody], [VerzoekType],
             [GeextraheerdeData], [Status], [ClubCode], [Pogingen], [TeamContactDoorstuurStatus])
        OUTPUT inserted.[Id] INTO @Geschreven
        SELECT @MessageId, @ConversationId, @Afzender, @Onderwerp, @OntvangstDatum, @EmailBody, @VerzoekType,
               @Data, 'BuitenScope', @ClubCode, 0, 'NietGestart'
        WHERE NOT EXISTS (SELECT 1 FROM [planner].[EmailVerwerking] WHERE [MessageId] = @MessageId);

        SELECT TOP 1 [Id] FROM @Geschreven;";

    /// <returns>Het verwerkings-id als er geschreven is, anders <c>null</c>.</returns>
    internal static async Task<int?> RegistreerAsync(string connectionString, string clubCode, AfgevallenBericht bericht)
    {
        using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        using var cmd = new SqlCommand(UpsertSql, conn);
        cmd.Parameters.AddWithValue("@MessageId", bericht.MessageId);
        cmd.Parameters.AddWithValue("@ConversationId", (object?)bericht.ConversationId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Afzender", bericht.Afzender);
        cmd.Parameters.AddWithValue("@Onderwerp", bericht.Onderwerp);
        cmd.Parameters.AddWithValue("@OntvangstDatum", bericht.OntvangstDatum);
        cmd.Parameters.AddWithValue("@EmailBody", (object?)bericht.Body ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@VerzoekType", bericht.VerzoekType);
        cmd.Parameters.Add("@Data", System.Data.SqlDbType.NVarChar, -1).Value = (object?)bericht.ClassificatieJson ?? DBNull.Value;
        cmd.Parameters.AddWithValue("@ClubCode", clubCode);
        return await cmd.ExecuteScalarAsync() as int?;
    }
}
