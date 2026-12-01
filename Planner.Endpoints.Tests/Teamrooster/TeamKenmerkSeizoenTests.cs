using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>Het seizoen van <c>PUT beheer/teams/{teamId}/snipperdag</c> (#2032): gevraagd en gevalideerd, of dat van vandaag.</summary>
public class TeamKenmerkSeizoenTests
{
    private static readonly SeizoenPeriode Volgend = new("2027/2028", D("2027-07-01"), D("2028-06-30"));
    private static readonly IReadOnlyList<SeizoenPeriode> Seizoenen = [new("2025/2026", D("2025-07-01"), D("2026-06-30")), Seizoen, Volgend];

    [Fact]
    public void Leeg_KiestHetSeizoenWaarinVandaagValt()
    {
        var (seizoen, fout) = TeamKenmerkEndpointCore.KiesSeizoen(null, Seizoenen, Vandaag);

        seizoen.Should().Be("2026/2027");
        fout.Should().BeNull();
        TeamKenmerkEndpointCore.KiesSeizoen("  ", Seizoenen, Vandaag).Seizoen.Should().Be("2026/2027");
    }

    [Theory]
    [InlineData("2027/2028")]
    [InlineData(" 2025/2026 ")]
    public void GevraagdSeizoenVanDeClub_WordtGekozen(string gevraagd)
    {
        var (seizoen, fout) = TeamKenmerkEndpointCore.KiesSeizoen(gevraagd, Seizoenen, Vandaag);

        seizoen.Should().Be(gevraagd.Trim());
        fout.Should().BeNull();
    }

    [Theory]
    [InlineData("2026-2027", TeamKenmerkEndpointCore.SeizoenFormaatMelding)]
    [InlineData("26/27", TeamKenmerkEndpointCore.SeizoenFormaatMelding)]
    [InlineData("2026/2027x", TeamKenmerkEndpointCore.SeizoenFormaatMelding)]
    [InlineData("2030/2031", TeamKenmerkEndpointCore.SeizoenOnbekendMelding)]
    public void OngeldigOfOnbekendSeizoen_Geeft400MetNederlandseMelding(string gevraagd, string melding)
    {
        var (seizoen, fout) = TeamKenmerkEndpointCore.KiesSeizoen(gevraagd, Seizoenen, Vandaag);

        seizoen.Should().BeNull();
        var bad = fout.Should().BeOfType<BadRequestObjectResult>().Which;
        bad.Value!.ToString().Should().Contain(melding);
    }

    [Fact]
    public void ZonderSeizoenenVanDeClub_IsLeegEen404EnGevraagdEen400()
    {
        TeamKenmerkEndpointCore.KiesSeizoen(null, [], Vandaag).Fout.Should().BeOfType<NotFoundObjectResult>();
        TeamKenmerkEndpointCore.KiesSeizoen("2026/2027", [], Vandaag).Fout.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task ZetSnipperdag_SchrijftNaarHetGevraagdeSeizoen()
    {
        (string Seizoen, bool Gebruikt)? geschreven = null;

        var antwoord = await TeamKenmerkEndpointCore.ZetSnipperdagAsync(
            new TeamSnipperdagAanvraag { Gebruikt = true, Seizoen = "2027/2028" }, 7, () => Task.FromResult(Seizoenen), Vandaag,
            (s, g) => { geschreven = (s, g); return Task.FromResult(true); });

        antwoord.Should().BeOfType<OkObjectResult>();
        geschreven.Should().Be(("2027/2028", true));
    }

    [Fact]
    public async Task ZetSnipperdag_ZonderSeizoenInDeBody_SchrijftNaarHetSeizoenVanVandaag()
    {
        string? geschreven = null;

        await TeamKenmerkEndpointCore.ZetSnipperdagAsync(
            new TeamSnipperdagAanvraag { Gebruikt = false }, 7, () => Task.FromResult(Seizoenen), Vandaag,
            (s, _) => { geschreven = s; return Task.FromResult(true); });

        geschreven.Should().Be("2026/2027");
    }

    [Fact]
    public async Task ZetSnipperdag_OngeldigSeizoen_SchrijftNietsEnHaaltGeenSeizoenenOp()
    {
        var geschreven = false;
        var opgehaald = false;

        var antwoord = await TeamKenmerkEndpointCore.ZetSnipperdagAsync(
            new TeamSnipperdagAanvraag { Gebruikt = true, Seizoen = "morgen" }, 7,
            () => { opgehaald = true; return Task.FromResult(Seizoenen); }, Vandaag,
            (_, _) => { geschreven = true; return Task.FromResult(true); });

        antwoord.Should().BeOfType<BadRequestObjectResult>();
        geschreven.Should().BeFalse();
        opgehaald.Should().BeFalse("het formaat is al zonder database te controleren");
    }

    [Fact]
    public async Task ZetSnipperdag_OnbekendSeizoenEnOnbekendTeam()
    {
        (await TeamKenmerkEndpointCore.ZetSnipperdagAsync(
            new TeamSnipperdagAanvraag { Gebruikt = true, Seizoen = "2030/2031" }, 7, () => Task.FromResult(Seizoenen), Vandaag,
            (_, _) => Task.FromResult(true))).Should().BeOfType<BadRequestObjectResult>();

        (await TeamKenmerkEndpointCore.ZetSnipperdagAsync(
            new TeamSnipperdagAanvraag { Gebruikt = true }, 7, () => Task.FromResult(Seizoenen), Vandaag,
            (_, _) => Task.FromResult(false))).Should().BeOfType<NotFoundObjectResult>();

        (await TeamKenmerkEndpointCore.ZetSnipperdagAsync(
            new TeamSnipperdagAanvraag(), 7, () => Task.FromResult(Seizoenen), Vandaag,
            (_, _) => Task.FromResult(true))).Should().BeOfType<BadRequestObjectResult>("gebruikt is verplicht");
    }
}
