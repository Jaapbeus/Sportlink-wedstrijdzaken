using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Planner.Endpoints.Teamrooster;
using SportlinkFunction.Planner;
using Xunit;
using Planner.Shared;

namespace FunctionApp.Tests.Planner;

/// <summary>Invoercontrole van het teamrooster-endpoint en de teamkenmerken (#2032) en de interne uitsluiting van de veldcheck; zonder database.</summary>
public class TeamKenmerkEndpointCoreTests
{
    [Theory]
    [InlineData("""{"categorie":"A"}""", "A")]
    [InlineData("""{"categorie":" B "}""", "B")]
    [InlineData("""{"categorie":null}""", null)]
    [InlineData("""{"categorie":""}""", null)]
    public void ControleerCategorie_Geldig_NormaliseertNaarABOfLeeg(string json, string? verwacht)
    {
        var verzoek = Newtonsoft.Json.JsonConvert.DeserializeObject<TeamCategorieAanvraag>(json);

        TeamKenmerkEndpointCore.ControleerCategorie(verzoek, out var categorie).Should().BeNull();
        categorie.Should().Be(verwacht);
    }

    [Theory]
    [InlineData("C")]
    [InlineData("a")]
    [InlineData("AB")]
    public void ControleerCategorie_Ongeldig_Geeft400(string waarde)
    {
        var resultaat = TeamKenmerkEndpointCore.ControleerCategorie(new TeamCategorieAanvraag { Categorie = waarde }, out _);

        resultaat.Should().BeOfType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>();
        TeamKenmerkEndpointCore.ControleerCategorie(null, out _).Should().BeOfType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>();
    }

    [Fact]
    public void ControleerSnipperdag_VerplichtTrueOfFalse()
    {
        TeamKenmerkEndpointCore.ControleerSnipperdag(new TeamSnipperdagAanvraag { Gebruikt = false }, out var uit).Should().BeNull();
        uit.Should().BeFalse();
        TeamKenmerkEndpointCore.ControleerSnipperdag(new TeamSnipperdagAanvraag { Gebruikt = true }, out var aan).Should().BeNull();
        aan.Should().BeTrue();
        TeamKenmerkEndpointCore.ControleerSnipperdag(new TeamSnipperdagAanvraag(), out _)
            .Should().BeOfType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>();
        TeamKenmerkEndpointCore.ControleerSnipperdag(null, out _).Should().BeOfType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>();
    }
}
