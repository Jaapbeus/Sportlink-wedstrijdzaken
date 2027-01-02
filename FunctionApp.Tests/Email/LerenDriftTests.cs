using System.Text.RegularExpressions;
using AwesomeAssertions;
using Planner.Shared.Email;
using SportlinkFunction.Email;
using Xunit;

namespace FunctionApp.Tests.Email;

/// <summary>
/// Bewaakt de afspraken van het leren vanuit de trace (#1568 deel C) die geen database nodig hebben:
/// de Blazor-lijst verzoektypen blijft gelijk aan de serverlijst, en de retentie raakt een admin-leermoment nooit.
/// De serverlijst tegen de (sinds #1716 slice 5 gedeelde) enum: <c>BerichtDomeinTypenTests</c> in Planner.Shared.Tests.
/// Bewust tekstueel (zelfde patroon als <c>VeldResolutieDriftTests</c>): draait in de gewone build, dus vóór een merge.
/// </summary>
public class LerenDriftTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "sportlink-wedstrijdzaken.sln")))
            dir = dir.Parent;
        dir.Should().NotBeNull("de testrunner moet ergens onder de repository-root draaien");
        return dir!.FullName;
    }

    private static string Lees(string relatiefPad)
    {
        var pad = Path.Combine(RepoRoot(), relatiefPad);
        File.Exists(pad).Should().BeTrue($"{relatiefPad} moet bestaan");
        return File.ReadAllText(pad);
    }

    [Fact]
    public void BlazorVerzoekTypeLijst_BlijftGelijkAanDeServerlijst()
    {
        var bron = Lees("BlazorAdmin/Shared/LeermomentFormulier.razor.cs");
        var blok = Regex.Match(bron, @"VerzoekTypes\s*=\s*\[(?<lijst>[^\]]*)\]").Groups["lijst"].Value;
        var namen = Regex.Matches(blok, "\"(?<naam>\\w+)\"").Select(m => m.Groups["naam"].Value).ToList();

        namen.Should().BeEquivalentTo(LeermomentInvoer.GeldigeVerzoekTypes);
    }

    [Theory]
    [InlineData("Database/planner/System Stored Procedures/sp_CleanupClassificatieCorrectie.sql", 1)]
    [InlineData("Database/planner/System Stored Procedures/sp_CleanupEmailVerwerking.sql", 1)]
    public void SqlServerRetentie_RaaktAlleenHerkomstReply(string pad, int minimaalAantal)
        => Regex.Matches(Lees(pad), @"\[Herkomst\]\s*=\s*N'Reply'").Count.Should().BeGreaterThanOrEqualTo(minimaalAantal,
            "een admin-leermoment is permanent (besluit eigenaar 2026-10-06)");

    [Fact]
    public void PostDeployment_RetentieprocedureskomenOvereenMetDeBronbestanden_EnLeggenDeUqNietTerug()
    {
        var script = Lees("Database/Script.PostDeployment1.sql");

        // De gedeployde definities (CREATE OR ALTER) moeten dezelfde Herkomst-guards hebben als de bronbestanden.
        Regex.Matches(script, @"WHERE\s+\[Herkomst\]\s*=\s*N'Reply'").Count.Should().BeGreaterThanOrEqualTo(1);
        script.Should().Contain("WHERE cc.[Herkomst] = N'Reply'");

        // Het oude ontdubbelblok mag admin-leermomenten (paar NULL, NULL) nooit als duplicaat verwijderen.
        script.Should().Contain("AND NOT EXISTS (SELECT 1 FROM sys.indexes\n                   WHERE name = 'UX_ClassificatieCorrectie_Paar'");
    }

    [Fact]
    public void PostgresRetentie_RaaktAlleenHerkomstReply()
    {
        var bron = Lees("Database.Postgres/PostgresCleanupProcedures.cs");

        Regex.Matches(bron, @"herkomst = 'Reply'").Count.Should().BeGreaterThanOrEqualTo(2,
            "de eigen 30-dagen-DELETE en de FK-opruiming van de verwerkingsrijen");
    }

    // #2107: de SQL Server-procedures kunnen EmailBewaartermijn niet lezen; deze test houdt het getal gelijk.
    [Theory]
    [InlineData("Database/planner/System Stored Procedures/sp_CleanupClassificatieCorrectie.sql", "sp_CleanupClassificatieCorrectie")]
    [InlineData("Database/planner/System Stored Procedures/sp_CleanupEmailVerwerking.sql", "sp_CleanupEmailVerwerking")]
    public void SqlServerRetentie_GebruiktDeGedeeldeBewaartermijn_InBronEnPostDeployment(string pad, string procedure)
    {
        var bron = Body(Lees(pad), "CREATE PROCEDURE");
        var gedeployd = Body(Lees("Database/Script.PostDeployment1.sql"), $"CREATE OR ALTER PROCEDURE [planner].[{procedure}]");

        foreach (var body in new[] { bron, gedeployd })
        {
            body.Should().Contain($"DECLARE @VerwijderVoor DATETIME = DATEADD(DAY, -{EmailBewaartermijn.Dagen}, GETUTCDATE());");
            body.Should().NotContain("geanonimiseerd]", "er is geen anonimiseringsfase meer");
            body.Should().NotContain("UPDATE [planner]", "na de bewaartermijn wordt alleen verwijderd");
        }
        gedeployd.ReplaceLineEndings().Should().EndWith(bron[bron.IndexOf("AS", StringComparison.Ordinal)..].ReplaceLineEndings());
    }

    [Fact]
    public void SqlServerRetentie_VerwijdertDeTrace_VoorDeVerwerkingsrij()
    {
        var bron = Lees("Database/planner/System Stored Procedures/sp_CleanupEmailVerwerking.sql").ReplaceLineEndings("\n");

        var trace = bron.IndexOf("DELETE FROM [planner].[EmailTrace]", StringComparison.Ordinal);
        trace.Should().BeGreaterThan(0);
        trace.Should().BeLessThan(bron.IndexOf("DELETE FROM [planner].[EmailVerwerking]\n", StringComparison.Ordinal));
    }

    private static string Body(string script, string kop)
    {
        var begin = script.IndexOf(kop, StringComparison.Ordinal);
        begin.Should().BeGreaterThanOrEqualTo(0, kop);
        var eind = script.IndexOf("\nEND;", begin, StringComparison.Ordinal);
        return script[begin..(eind + "\nEND;".Length)];
    }

    [Fact]
    public void Migratie039_ZetRlsOpDeNieuweTabel_EnMaaktDeVerwerkingIdsNullable()
    {
        var sql = Lees("Database.Postgres/migrations/039_leren_van_de_trace.sql");

        sql.Should().Contain("ALTER TABLE planner.onbekendeteamtekst ENABLE ROW LEVEL SECURITY;");
        sql.Should().Contain("ALTER COLUMN origineleverwerkingid DROP NOT NULL");
        sql.Should().Contain("ALTER COLUMN correctionverwerkingid DROP NOT NULL");
        sql.Should().NotContain("REFERENCES planner.emailverwerking", "een admin-leermoment en de wachtrij mogen geen harde FK hebben (#424)");
    }
}
