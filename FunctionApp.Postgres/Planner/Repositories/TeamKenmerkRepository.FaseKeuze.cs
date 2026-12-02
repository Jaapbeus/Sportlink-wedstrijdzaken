using Npgsql;
using NpgsqlTypes;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Planner.Repositories;

internal static partial class TeamKenmerkRepository
{
    internal static async Task<bool> ZetFaseKeuzeAsync(string connectionString, string clubCode, int teamId,
        string seizoen, TeamFaseKeuzeAanvraag keuze)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var transactie = await conn.BeginTransactionAsync();
        await using var team = new NpgsqlCommand(
            "SELECT teamid FROM public.teams WHERE clubcode=@clubcode AND teamid=@teamid FOR UPDATE", conn, transactie);
        team.Parameters.AddWithValue("clubcode", clubCode);
        team.Parameters.AddWithValue("teamid", teamId);
        if (await team.ExecuteScalarAsync() is null) return false;

        await using var cmd = new NpgsqlCommand("""
            INSERT INTO public.teamfasekeuze (clubcode,teamid,seizoen,categoriekeuze,handmatigecategorie,regiokeuze)
            VALUES (@clubcode,@teamid,@seizoen,@catkeuze,@categorie,@regiokeuze)
            ON CONFLICT (clubcode,teamid,seizoen) DO UPDATE SET
                categoriekeuze=COALESCE(EXCLUDED.categoriekeuze,teamfasekeuze.categoriekeuze),
                handmatigecategorie=CASE WHEN EXCLUDED.categoriekeuze IS NULL THEN teamfasekeuze.handmatigecategorie
                                         ELSE EXCLUDED.handmatigecategorie END,
                regiokeuze=COALESCE(EXCLUDED.regiokeuze,teamfasekeuze.regiokeuze);
            DELETE FROM public.teamkalenderregio WHERE clubcode=@clubcode AND teamid=@teamid AND seizoen=@seizoen
                AND @regiokeuze IN ('sportlink','clubstandaard');
            INSERT INTO public.teamkalenderregio (clubcode,teamid,seizoen,regio)
            SELECT @clubcode,@teamid,@seizoen,@regio WHERE @regiokeuze='handmatig'
            ON CONFLICT (clubcode,teamid,seizoen) DO UPDATE SET regio=EXCLUDED.regio;
            """, conn, transactie);
        BindTeamSeizoen(cmd.Parameters, clubCode, teamId, seizoen);
        void Tekst(string naam, string? waarde) =>
            cmd.Parameters.AddWithValue(naam, NpgsqlDbType.Varchar, (object?)waarde ?? DBNull.Value);
        Tekst("catkeuze", keuze.CategorieKeuze);
        Tekst("categorie", keuze.Categorie);
        Tekst("regiokeuze", keuze.RegioKeuze);
        Tekst("regio", keuze.KalenderRegio);
        await cmd.ExecuteNonQueryAsync();
        await transactie.CommitAsync();
        return true;
    }
}
