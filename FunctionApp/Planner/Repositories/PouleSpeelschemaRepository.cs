using Microsoft.Data.SqlClient;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Sync;

namespace SportlinkFunction.Planner;

/// <summary>
/// SQL Server-query's voor het speelschema per poule (#2045): de sync leest de teamrijen en bewaart de samenvatting van
/// <c>/poule-indeling</c> in <c>dbo.PouleSpeelschema</c>; het teamrooster leest het schema van de poule van een team.
/// Alleen query's en parameterbinding; de keuzes staan in <see cref="PouleSpeelschema"/> en
/// <see cref="PouleSpeelschemaSync"/>. Postgres-tegenhanger: <c>PouleSpeelschemaRepository</c> in <c>FunctionApp.Postgres</c>.
/// </summary>
internal static class PouleSpeelschemaRepository
{
    /// <summary>Alle teamrijen van de club met een poulecode (<c>his.teams</c>); de sync kiest daar de seniorenpoules uit.</summary>
    internal static async Task<IReadOnlyList<PouleTeamRij>> LeesTeamrijenAsync(string connectionString, string clubCode)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand($@"
            SELECT t.[poulecode], t.[competitiesoort], t.[leeftijdscategorie], t.[competitienaam], t.[klasse]
            FROM [his].[teams] t
            WHERE t.[poulecode] IS NOT NULL AND {ClubScope.HisFilter("t")}", conn);
        ClubScope.AddHisParams(cmd, clubCode);
        var rijen = new List<PouleTeamRij>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            rijen.Add(new PouleTeamRij(reader.GetInt64(0), Tekst(reader, 1), Tekst(reader, 2), Tekst(reader, 3), Tekst(reader, 4)));
        return rijen;
    }

    /// <summary>Zet de rij van één poule (nieuw of bijgewerkt); <c>OpgehaaldOp</c> is het moment van schrijven (UTC).</summary>
    internal static async Task BewaarAsync(string connectionString, string clubCode, long poulecode, PouleSamenvatting samenvatting)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(@"
            UPDATE [dbo].[PouleSpeelschema]
               SET [Speelschema] = @speelschema, [AantalTeams] = @aantalTeams, [OpgehaaldOp] = GETUTCDATE()
             WHERE [ClubCode] = @clubCode AND [PouleCode] = @pouleCode;
            IF @@ROWCOUNT = 0
                INSERT INTO [dbo].[PouleSpeelschema] ([ClubCode], [PouleCode], [Speelschema], [AantalTeams], [OpgehaaldOp])
                VALUES (@clubCode, @pouleCode, @speelschema, @aantalTeams, GETUTCDATE());", conn);
        cmd.Parameters.AddWithValue("@clubCode", clubCode);
        cmd.Parameters.AddWithValue("@pouleCode", poulecode);
        cmd.Parameters.Add("@speelschema", System.Data.SqlDbType.SmallInt).Value = (object?)(short?)samenvatting.Speelschema ?? DBNull.Value;
        cmd.Parameters.Add("@aantalTeams", System.Data.SqlDbType.SmallInt).Value = (short)Math.Min(samenvatting.AantalTeams, short.MaxValue);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Het speelschema (12 of 14) van de poule van de reguliere competitie van het team, of null als de poule niet
    /// eenduidig is, nog niet is opgehaald of geen bekend schema heeft.
    /// </summary>
    internal static async Task<int?> HaalSpeelschemaOpAsync(string connectionString, string clubCode, RoosterTeam team)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        var schrijfwijzen = await PlannerMatchRepository.TeamSchrijfwijzenVoorIdAsync(conn, clubCode, team.TeamId);
        var teamrijen = new List<(string? Teamnaam, string? Competitiesoort, long? Poulecode)>();
        await using (var cmd = new SqlCommand($@"
            SELECT t.[teamnaam], t.[competitiesoort], t.[poulecode]
            FROM [his].[teams] t
            WHERE t.[poulecode] IS NOT NULL AND {ClubScope.HisFilter("t")}", conn))
        {
            ClubScope.AddHisParams(cmd, clubCode);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                teamrijen.Add((Tekst(reader, 0), Tekst(reader, 1), reader.GetInt64(2)));
        }

        if (PouleSpeelschema.KiesPoulecode(teamrijen, schrijfwijzen) is not { } poulecode)
            return null;

        await using var schema = new SqlCommand(
            "SELECT [Speelschema] FROM [dbo].[PouleSpeelschema] WHERE [ClubCode] = @clubCode AND [PouleCode] = @pouleCode", conn);
        schema.Parameters.AddWithValue("@clubCode", clubCode);
        schema.Parameters.AddWithValue("@pouleCode", poulecode);
        var waarde = await schema.ExecuteScalarAsync();
        return PouleSpeelschema.NaarSchema(waarde is short s ? s : null);
    }

    private static string? Tekst(SqlDataReader reader, int kolom) => reader.IsDBNull(kolom) ? null : reader.GetString(kolom);
}
