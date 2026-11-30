using AwesomeAssertions;
using Xunit;

namespace FunctionApp.Tests.Sync;

public sealed class SqlServerTestDoelTests
{
    [Fact]
    public void ZijnGelijk_ZelfdeServerEnDatabase_WordtAccepteerd()
    {
        SqlServerTestDoel.ZijnGelijk(
            "Server=localhost,1433;Database=TestDb;User Id=sa;Password=a;",
            "Data Source= LOCALHOST,1433 ;Initial Catalog=testdb;User Id=andere;Password=b;Pooling=true;")
            .Should().BeTrue();
    }

    [Fact]
    public void ZijnGelijk_AndereServer_WordtGeweigerd()
    {
        SqlServerTestDoel.ZijnGelijk(
            "Server=localhost,14335;Database=TestDb;User Id=sa;Password=a;",
            "Server=localhost,14336;Database=TestDb;User Id=sa;Password=a;")
            .Should().BeFalse();
    }

    [Fact]
    public void ZijnGelijk_AndereDatabase_WordtGeweigerd()
    {
        SqlServerTestDoel.ZijnGelijk(
            "Server=localhost,1433;Database=TestDb;User Id=sa;Password=a;",
            "Server=localhost,1433;Database=AndereDb;User Id=sa;Password=a;")
            .Should().BeFalse();
    }
}
