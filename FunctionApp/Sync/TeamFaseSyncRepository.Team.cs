using System.Data;
using Microsoft.Data.SqlClient;

namespace SportlinkFunction;

internal static partial class TeamFaseSyncRepository
{
    internal static async Task VerplaatsTeamAsync(SqlConnection conn, SqlTransaction transactie, string clubCode, int van, int naar)
    {
        await using var cmd = new SqlCommand("""
            DECLARE @aantal int, @categorieen int;
            SELECT @aantal=count(*), @categorieen=count(DISTINCT Categorie) FROM dbo.Teams WITH (UPDLOCK,HOLDLOCK)
                WHERE ClubCode=@club AND TeamId IN (@van,@naar);
            IF @aantal<>2 THROW 52064,'Canonieke teams horen niet beide bij de club.',1;

            IF @categorieen>1 OR EXISTS (
                SELECT a.Seizoen,a.DeelnameSleutel FROM dbo.TeamFaseIndeling a WHERE a.ClubCode=@club AND a.TeamId=@van
                INTERSECT SELECT b.Seizoen,b.DeelnameSleutel FROM dbo.TeamFaseIndeling b WHERE b.ClubCode=@club AND b.TeamId=@naar
            ) OR EXISTS (
                SELECT 1 FROM dbo.TeamFaseKeuze a JOIN dbo.TeamFaseKeuze b ON a.ClubCode=b.ClubCode AND a.Seizoen=b.Seizoen
                WHERE a.ClubCode=@club AND a.TeamId=@van AND b.TeamId=@naar
                  AND (a.CategorieKeuze<>b.CategorieKeuze OR a.HandmatigeCategorie<>b.HandmatigeCategorie OR a.RegioKeuze<>b.RegioKeuze)
            ) OR EXISTS (
                SELECT 1 FROM dbo.TeamKalenderRegio a JOIN dbo.TeamKalenderRegio b ON a.ClubCode=b.ClubCode AND a.Seizoen=b.Seizoen
                WHERE a.ClubCode=@club AND a.TeamId=@van AND b.TeamId=@naar AND a.Regio<>b.Regio
            ) OR EXISTS (
                SELECT 1 FROM dbo.TeamKalenderRegio r JOIN dbo.TeamFaseKeuze k ON r.ClubCode=k.ClubCode AND r.Seizoen=k.Seizoen
                WHERE r.ClubCode=@club AND r.TeamId IN (@van,@naar) AND k.TeamId IN (@van,@naar) AND k.TeamId<>r.TeamId
                  AND k.RegioKeuze IN ('sportlink','clubstandaard')
            ) OR EXISTS (
                SELECT 1 FROM dbo.TeamFaseKeuze k JOIN dbo.Teams t ON k.ClubCode=t.ClubCode
                LEFT JOIN dbo.TeamFaseKeuze eigen ON eigen.ClubCode=t.ClubCode AND eigen.TeamId=t.TeamId AND eigen.Seizoen=k.Seizoen
                WHERE k.ClubCode=@club AND k.TeamId IN (@van,@naar) AND t.TeamId IN (@van,@naar) AND t.TeamId<>k.TeamId
                  AND eigen.CategorieKeuze IS NULL AND t.Categorie IS NOT NULL
                  AND (k.CategorieKeuze='sportlink' OR k.HandmatigeCategorie<>t.Categorie)
            ) THROW 52065,'Conflicterende teamkenmerken vereisen beoordeling voordat teams worden samengevoegd.',1;

            UPDATE b SET Categorie=a.Categorie FROM dbo.Teams b JOIN dbo.Teams a ON a.ClubCode=b.ClubCode
                WHERE b.TeamId=@naar AND a.TeamId=@van AND b.Categorie IS NULL AND a.Categorie IS NOT NULL;
            UPDATE dbo.TeamFaseIndeling SET TeamId=@naar WHERE ClubCode=@club AND TeamId=@van;
            UPDATE b SET CategorieKeuze=coalesce(b.CategorieKeuze,a.CategorieKeuze),
                RegioKeuze=coalesce(b.RegioKeuze,a.RegioKeuze),HandmatigeCategorie=coalesce(b.HandmatigeCategorie,a.HandmatigeCategorie)
                FROM dbo.TeamFaseKeuze b JOIN dbo.TeamFaseKeuze a ON a.ClubCode=b.ClubCode AND a.Seizoen=b.Seizoen
                WHERE b.ClubCode=@club AND b.TeamId=@naar AND a.TeamId=@van;
            DELETE a FROM dbo.TeamFaseKeuze a JOIN dbo.TeamFaseKeuze b ON b.ClubCode=a.ClubCode AND b.Seizoen=a.Seizoen
                WHERE a.ClubCode=@club AND a.TeamId=@van AND b.TeamId=@naar;
            UPDATE dbo.TeamFaseKeuze SET TeamId=@naar WHERE ClubCode=@club AND TeamId=@van;
            DELETE a FROM dbo.TeamKalenderRegio a JOIN dbo.TeamKalenderRegio b ON b.ClubCode=a.ClubCode AND b.Seizoen=a.Seizoen
                WHERE a.ClubCode=@club AND a.TeamId=@van AND b.TeamId=@naar;
            UPDATE dbo.TeamKalenderRegio SET TeamId=@naar WHERE ClubCode=@club AND TeamId=@van;
            """, conn, transactie);
        cmd.Parameters.Add("@club", SqlDbType.NVarChar, 20).Value = clubCode;
        cmd.Parameters.Add("@van", SqlDbType.Int).Value = van;
        cmd.Parameters.Add("@naar", SqlDbType.Int).Value = naar;
        try { await cmd.ExecuteNonQueryAsync(); }
        catch (SqlException ex) when (ex.Number is 52064 or 52065)
        {
            throw new InvalidOperationException("Canonieke teamoverdracht vereist beoordeling van de teamkenmerken.", ex);
        }
    }
}
