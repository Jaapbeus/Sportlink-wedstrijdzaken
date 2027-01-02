using AwesomeAssertions;
using FunctionApp.Tests.Feedback;
using Microsoft.Data.SqlClient;
using Planner.Shared.Email;
using SportlinkFunction.Admin;
using SportlinkFunction.Email;

namespace FunctionApp.Tests.Email;

/// <summary>
/// #2107 op een echte SQL Server: afgevallen berichten, het detail voor de beheerder en de opruiming na 30 dagen.
/// Draait alleen met <c>SQLSERVER_TEST_CONNECTION_STRING</c> naar een wegwerpdatabase, opgebouwd met
/// <c>Database/Script.PostDeployment1.sql</c>. Let op: de opruimprocedure werkt op alle clubs in die database.
/// </summary>
public class SqlServerEmaillogIntegrationTests
{
    private const string Club = "ZEMAIL2107";

    private static string Cs => Environment.GetEnvironmentVariable(SqlServerFactAttribute.EnvVar)!;

    private static InkomendBericht Bericht(string messageId) => new()
    {
        MessageId = messageId,
        Afzender = "trainer@voorbeeld.nl",
        Onderwerp = "Vraag over zaterdag",
        OntvangstDatum = DateTime.UtcNow
    };

    [SqlServerFact]
    public async Task AfgevallenBericht_IsIdempotent_EnOverschrijftNooitEenBeantwoordeRij()
    {
        await SchoonAsync();
        var repository = new SqlEmailPersistenceRepository(Cs);
        var messageId = $"afgevallen-{Guid.NewGuid():N}";
        var bericht = AfgevallenBericht.Van(Bericht(messageId), "c1", "De tekst", AfvalReden.UitgeslotenAdres, null);

        var eerste = await repository.RegistreerAfgevallenAsync(bericht, Club, "1.0.0.0");
        var tweede = await repository.RegistreerAfgevallenAsync(bericht, Club, "1.0.0.0");

        eerste.Should().NotBeNull();
        tweede.Should().BeNull("een al geregistreerde rij wordt niet opnieuw geschreven");
        var stand = await repository.HaalVerwerkingStandOpAsync(messageId);
        (stand!.Status, stand.Pogingen).Should().Be(("BuitenScope", 0));

        // Opnieuw aangeboden en nu wel verwerkt: de rij gaat uit de definitieve status.
        (await repository.VerhoogPogingenAsync(stand.VerwerkingId, 0, "BuitenScope")).Should().BeTrue();
        (await repository.HaalVerwerkingStandOpAsync(messageId))!.Status.Should().Be("Ontvangen");

        await ExecAsync("UPDATE [planner].[EmailVerwerking] SET [Status] = 'AntwoordVerstuurd', [IsBeantwoord] = 1 WHERE [Id] = @Id",
            ("@Id", stand.VerwerkingId));
        (await repository.RegistreerAfgevallenAsync(bericht, Club, "1.0.0.0")).Should().BeNull();
        (await repository.HaalVerwerkingStandOpAsync(messageId))!.Status.Should().Be("AntwoordVerstuurd");
    }

    [SqlServerFact]
    public async Task Detail_IsClubGebonden_EnDeLijstHeeftGeenInhoud()
    {
        await SchoonAsync();
        var id = await RijAsync("detail", dagenOud: 1);

        var lijst = await AdminEmailLogRepository.GetAsync(Club, null, null, null, 10, Cs);
        var detail = await AdminEmailLogRepository.GetDetailAsync(Club, id, Cs);

        lijst.Should().ContainSingle().Which.Keys.Should().Contain(["Afzender", "Onderwerp"]).And.NotContain("EmailBody");
        detail!["EmailBody"].Should().Be("De tekst");
        detail.Keys.Should().Contain(["AntwoordEmail", "Pogingen", "IsBeantwoord", "mta_inserted", "HeeftTrace"]);
        (await AdminEmailLogRepository.GetDetailAsync("ZANDERECLUB", id, Cs)).Should().BeNull();
        (await AdminEmailLogRepository.GetMessageIdAsync("ZANDERECLUB", id, Cs)).Should().BeNull();
        (await AdminEmailLogRepository.GetMessageIdAsync(Club, id, Cs)).Should().StartWith("detail-");
    }

    [SqlServerFact]
    public async Task Cleanup_Na30Dagen_VerwijdertRijTraceEnReplyLeermoment_MaarNietEerder()
    {
        await SchoonAsync();
        var oud = await RijAsync("oud", dagenOud: 31);
        var recent = await RijAsync("recent", dagenOud: EmailBewaartermijn.InnameDagen);
        foreach (var id in new[] { oud, recent })
            await ExecAsync(@"INSERT INTO [planner].[EmailTrace] ([VerwerkingId], [ClubCode], [VerzoekType], [Zekerheid], [TraceJson], [AppVersie])
                              VALUES (@Id, @Club, 'BuitenScope', 'Zeker', N'{}', '1.0.0.0')", ("@Id", id), ("@Club", Club));
        await ExecAsync(@"INSERT INTO [planner].[ClassificatieCorrectie]
                              ([ClubCode], [Herkomst], [OrigineleVerwerkingId], [CorrectionVerwerkingId], [OrigineelVerzoekType], [AfgeleidJuistType], [CorrectieSamenvatting])
                          VALUES (@Club, 'Reply', @Oud, @Recent, 'BuitenScope', 'HerplanVerzoek', N'reply'),
                                 (@Club, 'Admin', NULL, NULL, 'BuitenScope', 'HerplanVerzoek', N'beheerder')",
            ("@Club", Club), ("@Oud", oud), ("@Recent", recent));

        await ExecAsync("EXEC [planner].[sp_CleanupEmailVerwerking]");

        (await TelAsync("SELECT COUNT(*) FROM [planner].[EmailVerwerking] WHERE [Id] = " + oud)).Should().Be(0);
        (await TelAsync("SELECT COUNT(*) FROM [planner].[EmailTrace] WHERE [VerwerkingId] = " + oud)).Should().Be(0);
        (await TelAsync("SELECT COUNT(*) FROM [planner].[EmailVerwerking] WHERE [Id] = " + recent + " AND [EmailBody] IS NOT NULL")).Should().Be(1);
        (await TelAsync("SELECT COUNT(*) FROM [planner].[EmailTrace] WHERE [VerwerkingId] = " + recent)).Should().Be(1);
        (await TelAsync($"SELECT COUNT(*) FROM [planner].[ClassificatieCorrectie] WHERE [ClubCode] = '{Club}' AND [Herkomst] = 'Reply'")).Should().Be(0);
        (await TelAsync($"SELECT COUNT(*) FROM [planner].[ClassificatieCorrectie] WHERE [ClubCode] = '{Club}' AND [Herkomst] = 'Admin'")).Should().Be(1);
    }

    private static async Task<int> RijAsync(string naam, int dagenOud)
    {
        await using var conn = new SqlConnection(Cs);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(@"
            INSERT INTO [planner].[EmailVerwerking]
                ([MessageId], [Afzender], [Onderwerp], [OntvangstDatum], [EmailBody], [VerzoekType], [Status], [ClubCode], [Pogingen], [mta_inserted])
            OUTPUT inserted.[Id]
            VALUES (@MessageId, 'trainer@voorbeeld.nl', N'Vraag over zaterdag', GETUTCDATE(), N'De tekst', 'Onbekend', 'Review', @Club, 1,
                    DATEADD(DAY, -@Dagen, GETUTCDATE()))", conn);
        cmd.Parameters.AddWithValue("@MessageId", $"{naam}-{Guid.NewGuid():N}");
        cmd.Parameters.AddWithValue("@Club", Club);
        cmd.Parameters.AddWithValue("@Dagen", dagenOud);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    private static async Task SchoonAsync()
        => await ExecAsync(@"DELETE FROM [planner].[ClassificatieCorrectie] WHERE [ClubCode] = @Club;
                             DELETE FROM [planner].[EmailTrace] WHERE [ClubCode] = @Club;
                             DELETE FROM [planner].[EmailVerwerking] WHERE [ClubCode] = @Club;", ("@Club", Club));

    private static async Task ExecAsync(string sql, params (string Naam, object Waarde)[] parameters)
    {
        await using var conn = new SqlConnection(Cs);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        foreach (var (naam, waarde) in parameters) cmd.Parameters.AddWithValue(naam, waarde);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<int> TelAsync(string sql)
    {
        await using var conn = new SqlConnection(Cs);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }
}
