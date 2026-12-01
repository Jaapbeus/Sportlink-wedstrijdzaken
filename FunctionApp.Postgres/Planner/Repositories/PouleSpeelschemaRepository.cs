using Npgsql;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Sync;

namespace FunctionApp.Postgres.Planner.Repositories;

/// <summary>
/// Postgres-query's voor het speelschema per poule (#2045): de sync leest de teamrijen en bewaart de samenvatting van
/// <c>/poule-indeling</c> in <c>public.poulespeelschema</c>; het teamrooster leest het schema van de poule van een
/// team. Alleen query's en parameterbinding; de keuzes staan in <see cref="PouleSpeelschema"/> en
/// <see cref="PouleSpeelschemaSync"/>. SQL Server-tegenhanger: <c>SportlinkFunction.Planner.PouleSpeelschemaRepository</c>.
/// </summary>
internal static class PouleSpeelschemaRepository
{
    /// <summary>Alle teamrijen van de club met een poulecode (<c>his.teams</c>); de sync kiest daar de seniorenpoules uit.</summary>
    internal static async Task<IReadOnlyList<PouleTeamRij>> LeesTeamrijenAsync(string connectionString, string clubCode)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        return await TeamRoosterRepository.LeesAsync(conn, $@"
            SELECT t.poulecode, t.competitiesoort, t.leeftijdscategorie, t.competitienaam, t.klasse
              FROM his.teams t
             WHERE t.poulecode IS NOT NULL AND {PostgresClubScope.HisFilter("t")}",
            p => BindHis(p, clubCode),
            r => new PouleTeamRij(r.GetInt64(0), Tekst(r, 1), Tekst(r, 2), Tekst(r, 3), Tekst(r, 4)));
    }

    /// <summary>Zet de rij van één poule (nieuw of bijgewerkt); <c>opgehaaldop</c> is het moment van schrijven (UTC).</summary>
    internal static async Task BewaarAsync(string connectionString, string clubCode, long poulecode, PouleSamenvatting samenvatting)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.poulespeelschema (clubcode, poulecode, speelschema, aantalteams, opgehaaldop)
            VALUES (@clubcode, @poulecode, @speelschema, @aantalteams, now())
            ON CONFLICT (clubcode, poulecode) DO UPDATE
               SET speelschema = EXCLUDED.speelschema, aantalteams = EXCLUDED.aantalteams, opgehaaldop = EXCLUDED.opgehaaldop", conn);
        cmd.Parameters.AddWithValue("clubcode", clubCode);
        cmd.Parameters.AddWithValue("poulecode", poulecode);
        cmd.Parameters.Add(new NpgsqlParameter("speelschema", NpgsqlTypes.NpgsqlDbType.Smallint) { Value = (object?)samenvatting.Speelschema ?? DBNull.Value });
        cmd.Parameters.AddWithValue("aantalteams", (short)Math.Min(samenvatting.AantalTeams, short.MaxValue));
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Het speelschema (12 of 14) van de poule van de reguliere competitie van het team, of null als de poule niet
    /// eenduidig is, nog niet is opgehaald of geen bekend schema heeft.
    /// </summary>
    internal static async Task<int?> HaalSpeelschemaOpAsync(string connectionString, string clubCode, RoosterTeam team)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        var schrijfwijzen = await PlannerMatchRepository.SchrijfwijzenVanTeamAsync(conn, clubCode, team.TeamId);
        var teamrijen = await TeamRoosterRepository.LeesAsync(conn, $@"
            SELECT t.teamnaam, t.competitiesoort, t.poulecode
              FROM his.teams t
             WHERE t.poulecode IS NOT NULL AND {PostgresClubScope.HisFilter("t")}",
            p => BindHis(p, clubCode),
            r => (Teamnaam: Tekst(r, 0), Competitiesoort: Tekst(r, 1), Poulecode: (long?)r.GetInt64(2)));
        if (PouleSpeelschema.KiesPoulecode(teamrijen, schrijfwijzen) is not { } poulecode)
            return null;

        var schemas = await TeamRoosterRepository.LeesAsync(conn,
            "SELECT speelschema FROM public.poulespeelschema WHERE clubcode = @clubcode AND poulecode = @poulecode",
            p => { p.AddWithValue("clubcode", clubCode); p.AddWithValue("poulecode", poulecode); },
            r => r.IsDBNull(0) ? (int?)null : r.GetInt16(0));
        return PouleSpeelschema.NaarSchema(schemas.FirstOrDefault());
    }

    private static string? Tekst(NpgsqlDataReader r, int kolom) => r.IsDBNull(kolom) ? null : r.GetString(kolom);

    private static void BindHis(NpgsqlParameterCollection p, string clubCode)
    {
        p.AddWithValue("clubcode", clubCode);
        p.AddWithValue("primaireclubcode", PostgresClubScope.Primary);
    }
}
