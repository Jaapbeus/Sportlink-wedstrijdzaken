using AwesomeAssertions;
using FunctionApp.Tests.Feedback;
using Microsoft.Data.SqlClient;
using SportlinkFunction;

namespace FunctionApp.Tests.Sync;

/// <summary>
/// Bewaakt (#2005) dat <c>SQLSERVER_TEST_CONNECTION_STRING</c> en <c>SqlConnectionString</c> naar
/// dezelfde server én database wijzen vóórdat een test een sessie inspecteert of beëindigt: de lease
/// verbindt via <c>SqlConnectionString</c>, en een sessie-id bestaat ook op een andere instantie.
/// </summary>
internal static class SqlServerTestDoel
{
    /// <summary>Gelijk als data source en initial catalog overeenkomen (hoofdletterongevoelig, getrimd).</summary>
    internal static bool ZijnGelijk(string eerste, string tweede)
    {
        var a = new SqlConnectionStringBuilder(eerste);
        var b = new SqlConnectionStringBuilder(tweede);
        return Gelijk(a.DataSource, b.DataSource) && Gelijk(a.InitialCatalog, b.InitialCatalog);
    }

    /// <summary>Faalt met een duidelijke melding als de twee verbindingsreeksen een ander doel hebben.</summary>
    internal static void ValideerZelfdeDoel()
    {
        var testReeks = Environment.GetEnvironmentVariable(SqlServerFactAttribute.EnvVar);
        testReeks.Should().NotBeNullOrWhiteSpace($"{SqlServerFactAttribute.EnvVar} moet gezet zijn");
        ZijnGelijk(testReeks!, SystemUtilities.DatabaseConfig.ConnectionString).Should().BeTrue(
            $"{SqlServerFactAttribute.EnvVar} en SqlConnectionString moeten dezelfde SQL Server-instantie en database " +
            "aanwijzen; de test beëindigt een sessie en mag nooit een andere instantie raken");
    }

    private static bool Gelijk(string x, string y) =>
        string.Equals(x?.Trim(), y?.Trim(), StringComparison.OrdinalIgnoreCase);
}
