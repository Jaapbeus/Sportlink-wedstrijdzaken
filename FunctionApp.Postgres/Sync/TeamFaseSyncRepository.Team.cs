using Npgsql;

namespace FunctionApp.Postgres.Sync;

internal static partial class TeamFaseSyncRepository
{
    /// <summary>De aliasoverdracht en teamverwijdering vallen onder dezelfde transactie van de canonicalisatie.</summary>
    internal static async Task VerplaatsTeamAsync(NpgsqlConnection conn, NpgsqlTransaction transactie, string clubCode, int van, int naar)
    {
        await using var cmd = new NpgsqlCommand("""
            SELECT count(*) FROM (
                SELECT teamid FROM public.teams WHERE clubcode=@club AND teamid IN (@van,@naar) ORDER BY teamid FOR UPDATE
            ) t
            """, conn, transactie);
        cmd.Parameters.AddWithValue("club", clubCode);
        cmd.Parameters.AddWithValue("van", van);
        cmd.Parameters.AddWithValue("naar", naar);
        if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) != 2)
            throw new InvalidOperationException("Canonieke teams horen niet beide bij de club.");

        cmd.CommandText = """
            SELECT (SELECT count(DISTINCT categorie) FROM public.teams WHERE teamid IN (@van,@naar))>1
            OR EXISTS (SELECT 1 FROM public.teamfaseindeling a JOIN public.teamfaseindeling b USING (clubcode,seizoen,deelnamesleutel)
                       WHERE a.clubcode=@club AND a.teamid=@van AND b.teamid=@naar)
            OR EXISTS (SELECT 1 FROM public.teamfasekeuze a JOIN public.teamfasekeuze b USING (clubcode,seizoen)
                       WHERE a.clubcode=@club AND a.teamid=@van AND b.teamid=@naar
                         AND (a.categoriekeuze<>b.categoriekeuze OR a.handmatigecategorie<>b.handmatigecategorie OR a.regiokeuze<>b.regiokeuze))
            OR EXISTS (SELECT 1 FROM public.teamkalenderregio a JOIN public.teamkalenderregio b USING (clubcode,seizoen)
                       WHERE a.clubcode=@club AND a.teamid=@van AND b.teamid=@naar AND a.regio<>b.regio)
            OR EXISTS (SELECT 1 FROM public.teamkalenderregio r JOIN public.teamfasekeuze k USING (clubcode,seizoen)
                       WHERE r.clubcode=@club AND r.teamid IN (@van,@naar) AND k.teamid IN (@van,@naar) AND k.teamid<>r.teamid
                         AND k.regiokeuze IN ('sportlink','clubstandaard'))
            OR EXISTS (SELECT 1 FROM public.teamfasekeuze k JOIN public.teams t USING (clubcode)
                       LEFT JOIN public.teamfasekeuze eigen ON eigen.clubcode=t.clubcode AND eigen.teamid=t.teamid AND eigen.seizoen=k.seizoen
                       WHERE k.clubcode=@club AND k.teamid IN (@van,@naar) AND t.teamid IN (@van,@naar) AND t.teamid<>k.teamid
                         AND eigen.categoriekeuze IS NULL AND t.categorie IS NOT NULL
                         AND (k.categoriekeuze='sportlink' OR k.handmatigecategorie<>t.categorie))
            """;
        if (await cmd.ExecuteScalarAsync() is true)
            throw new InvalidOperationException("Conflicterende teamkenmerken vereisen beoordeling voordat teams worden samengevoegd.");

        cmd.CommandText = """
            UPDATE public.teams b SET categorie=a.categorie FROM public.teams a
                WHERE a.teamid=@van AND b.teamid=@naar AND b.categorie IS NULL AND a.categorie IS NOT NULL;
            UPDATE public.teamfaseindeling SET teamid=@naar WHERE clubcode=@club AND teamid=@van;
            INSERT INTO public.teamfasekeuze (clubcode,teamid,seizoen,categoriekeuze,regiokeuze,handmatigecategorie)
                SELECT clubcode,@naar,seizoen,categoriekeuze,regiokeuze,handmatigecategorie FROM public.teamfasekeuze
                WHERE clubcode=@club AND teamid=@van ON CONFLICT (clubcode,teamid,seizoen) DO UPDATE SET
                    categoriekeuze=coalesce(teamfasekeuze.categoriekeuze,excluded.categoriekeuze),
                    regiokeuze=coalesce(teamfasekeuze.regiokeuze,excluded.regiokeuze),
                    handmatigecategorie=coalesce(teamfasekeuze.handmatigecategorie,excluded.handmatigecategorie);
            DELETE FROM public.teamfasekeuze WHERE clubcode=@club AND teamid=@van;
            INSERT INTO public.teamkalenderregio (clubcode,teamid,seizoen,regio)
                SELECT clubcode,@naar,seizoen,regio FROM public.teamkalenderregio WHERE clubcode=@club AND teamid=@van
                ON CONFLICT (clubcode,teamid,seizoen) DO NOTHING;
            DELETE FROM public.teamkalenderregio WHERE clubcode=@club AND teamid=@van;
            """;
        await cmd.ExecuteNonQueryAsync();
    }
}
