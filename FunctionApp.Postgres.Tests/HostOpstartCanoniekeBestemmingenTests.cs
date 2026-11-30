using Azure.Data.Tables;
using Azure.Storage.Queues;
using AwesomeAssertions;
using Npgsql;
using Planner.Shared.Infrastructure;
using Xunit;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// De hostopstartcontrole (#2015, <c>scripts/ci/check-host-opstart.sh</c>) bouwt zelf de
/// verbindingsreeksen voor de host. Hier bewijzen de ECHTE clients uit de vastgepinde pakketten dat
/// die canonieke vorm uitsluitend op 127.0.0.1 met de verwachte poort uitkomt — zonder verbinding te
/// openen. De vorm komt uit <c>scripts/ci/lib/host-opstart-canoniek.verwacht.txt</c>; de shell-zelftest
/// eist dat het script exact dat bestand oplevert, zodat script en deze test niet stil uiteenlopen.
/// De blobclient zit niet in deze app (alleen de host gebruikt blobopslag, met hetzelfde eindpunt uit
/// dezelfde reeks); queue en table lopen via <see cref="OpslagVerbinding"/>, het codepad van de app.
/// </summary>
public class HostOpstartCanoniekeBestemmingenTests
{
    // Plaatshouders in het voorbeeldbestand en vervangers met alle toegestane bijzondere tekens
    // (wachtwoordklasse [A-Za-z0-9._~+/-], base64-sleutel met '+', '/' en padding): die mogen de
    // ontleding niet veranderen.
    private const string WachtwoordPlaatshouder = "wegwerpwachtwoord-niet-geheim";
    private const string SleutelPlaatshouder = "dGVzdA==";
    private const string WachtwoordMetAlleTekens = "Ab9._~+/-zZ";
    private const string SleutelMetAlleTekens = "ab+/cd9Z+/==";

    private static readonly QueueClientOptions QueueOpties = new();

    private static Dictionary<string, string> Voorbeelden()
    {
        var map = new DirectoryInfo(AppContext.BaseDirectory);
        while (map != null && !File.Exists(Pad(map.FullName)))
            map = map.Parent;
        if (map == null) throw new InvalidOperationException("scripts/ci/lib/host-opstart-canoniek.verwacht.txt niet gevonden.");
        return File.ReadAllLines(Pad(map.FullName))
            .Where(r => r.Length > 0 && !r.StartsWith('#'))
            .Select(r => r.Split('\t', 2))
            .ToDictionary(d => d[0], d => d[1]);
    }

    private static string Pad(string root) => Path.Combine(root, "scripts", "ci", "lib", "host-opstart-canoniek.verwacht.txt");

    [Fact]
    public void Voorbeeldbestand_BevatPreciesDeDrieVormen()
    {
        Voorbeelden().Keys.Should().BeEquivalentTo(["postgres", "storage-expliciet", "storage-kort"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Postgres_ViaDeNormalisatieVanDeApp_AlleenLoopbackMetDeVerwachtePoort(bool alleTekens)
    {
        var reeks = Voorbeelden()["postgres"];
        if (alleTekens) reeks = reeks.Replace(WachtwoordPlaatshouder, WachtwoordMetAlleTekens, StringComparison.Ordinal);

        var effectief = new NpgsqlConnectionStringBuilder(PostgresDatabaseConfig.BuildNormalization(reeks).ConnectionString);

        effectief.Host.Should().Be("127.0.0.1");
        effectief.Port.Should().Be(55532);
        effectief.Database.Should().Be("sportlink_hostcheck");
        effectief.Password.Should().Be(alleTekens ? WachtwoordMetAlleTekens : WachtwoordPlaatshouder);
    }

    [Theory]
    [InlineData("storage-expliciet", false, 21001, 21002)]
    [InlineData("storage-expliciet", true, 21001, 21002)]
    [InlineData("storage-kort", false, 10001, 10002)]
    public void Storage_EchteClients_AlleenLoopbackMetDeVerwachtePoort(string soort, bool alleTekens, int queuePoort, int tablePoort)
    {
        var reeks = Voorbeelden()[soort];
        if (alleTekens) reeks = reeks.Replace(SleutelPlaatshouder, SleutelMetAlleTekens, StringComparison.Ordinal);
        string? Instelling(string naam) => naam == "AzureWebJobsStorage" ? reeks : null;

        Uri[] queueUris =
        [
            new QueueServiceClient(reeks).Uri,
            OpslagVerbinding.MaakQueueClient("sync-jobs", QueueOpties, Instelling).Uri,
        ];
        Uri[] tableUris =
        [
            new TableServiceClient(reeks).Uri,
            OpslagVerbinding.MaakTableClient("NoodmailThrottle", Instelling).Uri,
        ];

        foreach (var uri in queueUris) VerwachtLoopback(uri, queuePoort);
        foreach (var uri in tableUris) VerwachtLoopback(uri, tablePoort);
    }

    private static void VerwachtLoopback(Uri uri, int poort)
    {
        uri.Host.Should().Be("127.0.0.1", $"{uri} moet op loopback uitkomen");
        uri.Port.Should().Be(poort, $"{uri} moet de eigen emulatorpoort gebruiken");
        uri.Scheme.Should().Be("http");
    }
}
