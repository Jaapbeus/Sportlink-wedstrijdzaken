using Npgsql;
using NpgsqlTypes;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;

namespace FunctionApp.Postgres.Email;

/// <summary>
/// Legt in fase 1 afgevallen berichten vast in <c>planner.emailverwerking</c> met hun korte trace (#2107).
/// SQL Server-tegenhanger: <c>FunctionApp/Email/AfgevallenBerichtOpslag.cs</c>.
/// </summary>
internal static class AfgevallenBerichtOpslag
{
    // Idempotent op messageid. Een beantwoorde, (mogelijk) verstuurde, afgeronde of al getraceerde rij wordt nooit overschreven,
    // en mta_inserted blijft staan zodat de bewaartermijn niet opschuift.
    private const string UpsertSql = @"
        INSERT INTO planner.emailverwerking
            (messageid, conversationid, afzender, onderwerp, ontvangstdatum, emailbody, verzoektype,
             geextraheerdedata, status, clubcode, pogingen, teamcontactdoorstuurstatus)
        VALUES
            (@messageid, @conversationid, @afzender, @onderwerp, @ontvangstdatum, @emailbody, @verzoektype,
             @data, 'BuitenScope', @clubcode, 0, 'NietGestart')
        ON CONFLICT (messageid) DO UPDATE SET
            status = 'BuitenScope',
            verzoektype = EXCLUDED.verzoektype,
            geextraheerdedata = COALESCE(EXCLUDED.geextraheerdedata, emailverwerking.geextraheerdedata),
            mta_modified = NOW()
        WHERE emailverwerking.clubcode = EXCLUDED.clubcode
          AND emailverwerking.isbeantwoord = FALSE
          AND emailverwerking.verstuurdnaar IS NULL
          AND emailverwerking.verzendpogingoputc IS NULL
          AND emailverwerking.status NOT IN ('AntwoordVerstuurd', 'GeenAntwoordNodig', 'BuitenScope')
          AND NOT EXISTS (SELECT 1 FROM planner.emailtrace t WHERE t.verwerkingid = emailverwerking.id)
        RETURNING id";

    /// <summary>Rij en trace in één transactie, zie <see cref="AfgevallenRegistratie.MetTraceAsync"/>.</summary>
    internal static async Task RegistreerAsync(
        string connectionString, string clubCode, AfgevallenBericht bericht, string appVersie)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await AfgevallenRegistratie.MetTraceAsync(conn,
            transactie => UpsertAsync(conn, (NpgsqlTransaction)transactie, clubCode, bericht),
            (transactie, id) => EmailTraceRepository.UpsertAsync(conn, (NpgsqlTransaction)transactie,
                EmailTraceRecord.Van(id, clubCode, bericht.VerzoekType, bericht.Trace, appVersie)));
    }

    private static async Task<int?> UpsertAsync(
        NpgsqlConnection conn, NpgsqlTransaction transactie, string clubCode, AfgevallenBericht bericht)
    {
        await using var cmd = new NpgsqlCommand(UpsertSql, conn, transactie);
        cmd.Parameters.AddWithValue("messageid", bericht.MessageId);
        cmd.Parameters.AddWithValue("conversationid", (object?)bericht.ConversationId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("afzender", bericht.Afzender);
        cmd.Parameters.AddWithValue("onderwerp", bericht.Onderwerp);
        cmd.Parameters.AddWithValue("ontvangstdatum", bericht.OntvangstDatum);
        cmd.Parameters.AddWithValue("emailbody", (object?)bericht.Body ?? DBNull.Value);
        cmd.Parameters.AddWithValue("verzoektype", bericht.VerzoekType);
        cmd.Parameters.Add(new NpgsqlParameter("data", NpgsqlDbType.Text) { Value = (object?)bericht.ClassificatieJson ?? DBNull.Value });
        cmd.Parameters.AddWithValue("clubcode", clubCode);
        return await cmd.ExecuteScalarAsync() as int?;
    }
}
