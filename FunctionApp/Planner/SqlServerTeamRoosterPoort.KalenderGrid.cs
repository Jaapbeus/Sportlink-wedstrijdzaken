using System.Data;
using Microsoft.Data.SqlClient;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Planner;

public sealed partial class SqlServerTeamRoosterPoort
{
    internal async Task<List<KalenderBronRij>> LeesKalenderGridDagenAsync(string seizoen)
    {
        await using var conn = await OpenAsync();
        await using var cmd = new SqlCommand("""
            SELECT v.[Regio], v.[Spoor], v.[Status], v.[Startdatum], d.[Datum], d.[DagType], d.[Fase]
              FROM [dbo].[KnvbKalenderVersie] v
              LEFT JOIN [dbo].[KnvbKalenderSpoorDag] d
                ON d.[Seizoen] = v.[Seizoen] AND d.[Regio] = v.[Regio] AND d.[Spoor] = v.[Spoor]
             WHERE v.[Seizoen] = @seizoen
             ORDER BY v.[Regio], v.[Spoor], d.[Datum]
            """, conn);
        cmd.Parameters.Add("@seizoen", SqlDbType.VarChar, 9).Value = seizoen;
        var dagen = new List<KalenderBronRij>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            dagen.Add(new KalenderBronRij(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                Datum(reader, 3), Datum(reader, 4), Tekst(reader, 5), reader.IsDBNull(6) ? null : reader.GetInt16(6)));
        return dagen;
    }

    internal async Task<List<KalenderTeamPoule>> LeesKalenderGridPoulesAsync()
    {
        await using var conn = await OpenAsync();
        await using var cmd = new SqlCommand($"""
            SELECT TeamId, Teamnaam FROM dbo.Teams WHERE ClubCode = @clubCode AND IsActief = 1
            UNION ALL
            SELECT a.TeamId, a.RuweTekst FROM dbo.TeamAliassen a
            JOIN dbo.Teams t ON t.ClubCode = a.ClubCode AND t.TeamId = a.TeamId
            WHERE a.ClubCode = @clubCode AND a.Status = 'validated' AND t.IsActief = 1;

            IF OBJECT_ID(N'his.teams', N'U') IS NOT NULL
            SELECT t.teamnaam, t.poulecode, t.competitiesoort, t.competitienaam, t.klasse, s.Speelschema
            FROM his.teams t
            LEFT JOIN dbo.PouleSpeelschema s ON s.ClubCode = @clubCode AND s.PouleCode = t.poulecode
            WHERE {ClubScope.HisFilter("t")};
            """, conn);
        ClubScope.AddHisParams(cmd, _clubCode);
        await using var r = await cmd.ExecuteReaderAsync();
        var namen = new List<(int, string)>();
        while (await r.ReadAsync())
            namen.Add((r.GetInt32(0), r.GetString(1)));
        if (!await r.NextResultAsync()) return [];
        var poules = new List<(string?, long?, string?, string?, string?, int?)>();
        while (await r.ReadAsync())
            poules.Add((Tekst(r, 0), r.IsDBNull(1) ? null : r.GetInt64(1), Tekst(r, 2),
                Tekst(r, 3), Tekst(r, 4), r.IsDBNull(5) ? null : r.GetInt16(5)));
        return KalenderGrid.KoppelPoules(namen, poules);
    }

    private static DateOnly? Datum(SqlDataReader r, int index) => r.IsDBNull(index) ? null : DateOnly.FromDateTime(r.GetDateTime(index));
}
