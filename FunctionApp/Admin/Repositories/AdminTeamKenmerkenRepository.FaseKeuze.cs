using System.Data;
using Microsoft.Data.SqlClient;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Admin;

internal static partial class AdminTeamKenmerkenRepository
{
    internal static async Task<bool> ZetFaseKeuzeAsync(string clubCode, string cs, int teamId,
        string seizoen, TeamFaseKeuzeAanvraag keuze)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand("""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            IF NOT EXISTS (SELECT 1 FROM dbo.Teams WITH (UPDLOCK,HOLDLOCK) WHERE ClubCode=@clubCode AND TeamId=@teamId)
            BEGIN
                ROLLBACK TRANSACTION;
                SELECT 0;
                RETURN;
            END
            UPDATE dbo.TeamFaseKeuze WITH (UPDLOCK,HOLDLOCK)
               SET CategorieKeuze=COALESCE(@catkeuze,CategorieKeuze),
                   HandmatigeCategorie=CASE WHEN @catkeuze IS NULL THEN HandmatigeCategorie ELSE @categorie END,
                   RegioKeuze=COALESCE(@regiokeuze,RegioKeuze)
             WHERE ClubCode=@clubCode AND TeamId=@teamId AND Seizoen=@seizoen;
            IF @@ROWCOUNT=0
                INSERT INTO dbo.TeamFaseKeuze (ClubCode,TeamId,Seizoen,CategorieKeuze,HandmatigeCategorie,RegioKeuze)
                VALUES (@clubCode,@teamId,@seizoen,@catkeuze,@categorie,@regiokeuze);
            IF @regiokeuze IN ('sportlink','clubstandaard')
                DELETE FROM dbo.TeamKalenderRegio WHERE ClubCode=@clubCode AND TeamId=@teamId AND Seizoen=@seizoen;
            IF @regiokeuze='handmatig'
            BEGIN
                UPDATE dbo.TeamKalenderRegio WITH (UPDLOCK,HOLDLOCK) SET Regio=@regio
                 WHERE ClubCode=@clubCode AND TeamId=@teamId AND Seizoen=@seizoen;
                IF @@ROWCOUNT=0
                    INSERT INTO dbo.TeamKalenderRegio (ClubCode,TeamId,Seizoen,Regio)
                    VALUES (@clubCode,@teamId,@seizoen,@regio);
            END
            COMMIT TRANSACTION;
            SELECT 1;
            """, conn);
        cmd.Parameters.AddWithValue("@clubCode", clubCode);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        void Tekst(string naam, int lengte, string? waarde) =>
            cmd.Parameters.Add(naam, SqlDbType.VarChar, lengte).Value = (object?)waarde ?? DBNull.Value;
        Tekst("@seizoen", 9, seizoen);
        Tekst("@catkeuze", 16, keuze.CategorieKeuze);
        Tekst("@categorie", 1, keuze.Categorie);
        Tekst("@regiokeuze", 16, keuze.RegioKeuze);
        Tekst("@regio", 20, keuze.KalenderRegio);
        return await cmd.ExecuteScalarAsync() is 1;
    }
}
