using System.Text.Json;
using AwesomeAssertions;
using FunctionApp.Postgres.Planner;
using Xunit;

namespace FunctionApp.Postgres.Tests.Planner;

/// <summary>
/// #1915: de koppelsleutels naar de Sportlink-veldplanner (<c>Wedstrijdnummer</c>, <c>PublicMatchId</c>) zijn alleen intern. Ze
/// staan niet in het API-antwoord van de Planning, zodat <c>openapi.yaml</c> en de Blazor-client ongewijzigd blijven.
/// </summary>
public class VeldbezettingItemContractTests
{
    [Fact]
    public void KoppelsleutelsStaanNietInHetApiAntwoord()
    {
        var item = new VeldbezettingItem(
            1, "A - B", "A", "B", "10:00", "veld 1", "regulier", "JO13", 75, 1m,
            Wedstrijdnummer: 101066, PublicMatchId: "M-NIET-TONEN");

        var json = JsonSerializer.Serialize(item);

        json.Should().NotContainEquivalentOf("Wedstrijdnummer");
        json.Should().NotContainEquivalentOf("PublicMatchId");
        json.Should().NotContain("M-NIET-TONEN");
        json.Should().Contain("\"WedstrijdCode\":1", "de bestaande velden blijven");
    }

    /// <summary>#2022: de knoppenbeperking wel in het antwoord, het eigen PublicMatchId nog steeds niet.</summary>
    [Fact]
    public void KnoppenbeperkingStaatWelInHetApiAntwoord_HetEigenPublicMatchIdNiet()
    {
        var item = new VeldbezettingItem(
            1, "A - B", "A", "B", "10:00", "veld 1", "regulier", "JO13", 75, 1m,
            Wedstrijdnummer: 101066, PublicMatchId: "M-NIET-TONEN", NummerDubbel: true, SportlinkDeeplinkId: "M-BLOK");

        var json = JsonSerializer.Serialize(item);

        json.Should().Contain("\"NummerDubbel\":true");
        json.Should().Contain("\"SportlinkDeeplinkId\":\"M-BLOK\"");
        json.Should().NotContainEquivalentOf("PublicMatchId");
        json.Should().NotContain("M-NIET-TONEN");
    }
}
