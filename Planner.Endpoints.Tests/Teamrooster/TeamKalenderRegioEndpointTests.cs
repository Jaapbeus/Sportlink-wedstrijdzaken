using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

public class TeamKalenderRegioEndpointTests
{
    [Theory]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(" West ", "West")]
    public async Task Overzicht_GebruiktDeClubstandaardEnHetGevraagdeSeizoen(string regio, string? verwacht)
    {
        var volgend = new SeizoenPeriode("2027/2028", D("2027-07-01"), D("2028-06-30"));
        var poort = new FakeTeamRoosterPoort { Instellingen = new(DayOfWeek.Saturday, false, regio), Seizoenen = [Seizoen, volgend] };
        var antwoord = await TeamKalenderRegioEndpointCore.OverzichtAsync(poort, volgend.Naam, Vandaag, seizoen =>
        {
            seizoen.Should().Be(volgend.Naam);
            return Task.FromResult(new List<TeamKenmerkDto> { new() { TeamId = 7, KalenderRegio = "Oost" } });
        });

        var overzicht = antwoord.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<TeamKenmerkenOverzicht>().Which;
        overzicht.ClubRegio.Should().Be(verwacht);
        overzicht.Seizoen.Should().Be(volgend.Naam);
        overzicht.Seizoenen.Should().Equal(volgend.Naam, Seizoen.Naam);
        overzicht.Teams.Should().ContainSingle().Which.KalenderRegio.Should().Be("Oost");
    }

    [Theory]
    [InlineData("2026/2027", "Midden")]
    [InlineData("2030/2031", "Oost")]
    [InlineData(null, "Oost")]
    public async Task OngeldigeKeuze_SchrijftNiets(string? seizoen, string regio)
    {
        var antwoord = await TeamKalenderRegioEndpointCore.ZetAsync(new() { Regio = regio, Seizoen = seizoen }, 7,
            new FakeTeamRoosterPoort().HaalSeizoenenOpAsync, (_, _) => throw new InvalidOperationException());
        antwoord.Should().BeOfType<BadRequestObjectResult>();
    }

    [Theory]
    [InlineData("Oost", true)]
    [InlineData(null, true)]
    [InlineData("Oost", false)]
    public async Task ZetOfWis_RegioInHetGevraagdeSeizoen(string? regio, bool teamBestaat)
    {
        var antwoord = await TeamKalenderRegioEndpointCore.ZetAsync(new() { Regio = regio, Seizoen = Seizoen.Naam }, 7,
            new FakeTeamRoosterPoort().HaalSeizoenenOpAsync, (seizoen, keuze) =>
            {
                seizoen.Should().Be(Seizoen.Naam);
                keuze.Should().Be(regio);
                return Task.FromResult(teamBestaat);
            });
        ((ObjectResult)antwoord).StatusCode.Should().Be(teamBestaat ? 200 : 404);
    }
}
