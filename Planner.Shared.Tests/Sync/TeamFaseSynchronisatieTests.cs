using Planner.Shared.Sync;
using Planner.Shared.Teamrooster;
using Xunit;

namespace Planner.Shared.Tests.Sync;

public class TeamFaseSynchronisatieTests
{
    private static readonly DateOnly December = new(2026, 12, 1);
    private const string Seizoen = "2026/2027";

    [Fact]
    public async Task NieuwsteFaseKanVoorProgrammaVerschijnen_AlleenBijGedateerdVoorgaandTeamEnSeizoen()
    {
        var bewezen = Rij(2, 100, Seizoen);
        var nieuw = Rij(3, 110, "");
        var nieuwSeizoen = Rij(1, 120, "");
        var anderTeam = nieuw with { Bron = nieuw.Bron with { TeamId = 4 } };
        var andereLeeftijd = nieuw with { Bron = nieuw.Bron with { Leeftijd = "Onder 17" } };
        var naOvergang = nieuw with { HuidigSeizoen = "2027/2028" };
        var resultaat = await TeamFaseSynchronisatie.VerwerkAsync(
            [bewezen, nieuw, nieuwSeizoen, anderTeam, andereLeeftijd, naOvergang], [], [], null, DateTimeOffset.UtcNow);
        Assert.Equal(4, resultaat.ZonderSeizoensanker);
        var volgend = Assert.Single(resultaat.Indelingen, i => i.Fase == 3);
        Assert.Equal(Seizoen, volgend.Seizoen);
        Assert.Null(volgend.Wedstrijdnummer);
        Assert.Equal(2, resultaat.Indelingen.Count);
    }

    [Theory]
    [InlineData("voorjaar", "najaar", true)]
    [InlineData("voorjaar", "1e fase", false)]
    [InlineData("voorjaar", "1e fase najaar", false)]
    [InlineData("voorjaar", "voorjaar", false)]
    [InlineData("2e fase", "najaar", false)]
    [InlineData("najaar", "voorjaar", false)]
    [InlineData("1e fase", "najaar", false)]
    [InlineData("", "najaar", false)]
    public async Task ReeksNeemtAlleenHetSeizoenVanDeEigenVoorgangerOver(string publicatie, string vorige, bool verwacht)
    {
        var anker = Reeks(vorige, 100, Seizoen);
        var nieuw = Reeks(publicatie, 200, "");
        var resultaat = await TeamFaseSynchronisatie.VerwerkAsync([anker, nieuw], [], [], null, DateTimeOffset.UtcNow);
        var eigenPoule = resultaat.Indelingen.Where(i => i.PouleCode == 200).ToList();
        if (!verwacht)
        {
            Assert.Empty(eigenPoule);
            Assert.Equal(1, resultaat.ZonderSeizoensanker);
            return;
        }

        var voorjaar = Assert.Single(eigenPoule);
        Assert.Equal((Seizoen, "voorjaar", "1e klasse"), (voorjaar.Seizoen, voorjaar.Reeks, voorjaar.Klasse));
        Assert.Null(voorjaar.Fase);
        Assert.Null(voorjaar.Wedstrijdcode);
        Assert.Null(voorjaar.EersteDuel);
        Assert.Null(voorjaar.OrganiserendDistrict);
        Assert.NotEqual("sportlink", voorjaar.CategorieBron);
    }

    [Fact]
    public async Task AfwijkendOnvolledigOfDubbelNajaarBewijstGeenVoorjaarsseizoen()
    {
        var anker = Reeks("najaar", 100, Seizoen);
        var voorjaar = Reeks("voorjaar", 200, "");
        TeamFaseWedstrijd[][] onbruikbaar =
        [
            [anker with { Bron = anker.Bron with { TeamId = 4 } }],
            [anker with { Bron = anker.Bron with { Leeftijd = "Onder 17" } }],
            [anker with { Bron = anker.Bron with { Seizoen = "2025/2026" } }],
            [anker with { Bron = anker.Bron with { Klasse = "Voorlopig" } }],
            [anker with { Bron = anker.Bron with { EersteDuel = null, LaatsteDuel = null } }],
            [anker, anker with { Bron = anker.Bron with { PouleCode = 101 } }],
        ];
        foreach (var kandidaten in onbruikbaar)
        {
            var resultaat = await TeamFaseSynchronisatie.VerwerkAsync([.. kandidaten, voorjaar], [], [], null, DateTimeOffset.UtcNow);
            Assert.DoesNotContain(resultaat.Indelingen, i => i.PouleCode == 200);
            Assert.Equal(1, resultaat.ZonderSeizoensanker);
        }
    }

    private static TeamFaseWedstrijd Reeks(string periode, long poule, string seizoen)
    {
        var rij = Rij(1, poule, seizoen);
        return rij with { Bron = rij.Bron with { Competitie = $"0310 Onder 23 {periode}", Leeftijd = "Onder 23" } };
    }

    [Fact]
    public async Task TweeGelijktijdigePoulesWordenEenControleversie_DieEenvolgendeRunHerbruikt()
    {
        var eerste = Rij(2, 100, Seizoen);
        var tweede = Rij(2, 110, Seizoen);
        var resultaat = await TeamFaseSynchronisatie.VerwerkAsync([eerste, tweede], [], [], null, DateTimeOffset.UtcNow);
        var c = Assert.Single(resultaat.Indelingen);
        Assert.Equal("conflict", c.CategorieBron);
        Assert.False(c.Definitief);
        Assert.Null(c.PouleCode);
        var opgeslagen = new TeamFaseVersie(c.TeamId,c.Seizoen,c.DeelnameSleutel,1,null,c.Competitie,null,false,
            null,c.CategorieBron,c.Signatuur,null,null,null,null);
        var herhaal = await TeamFaseSynchronisatie.VerwerkAsync([tweede, eerste], [opgeslagen], [], null, DateTimeOffset.UtcNow);
        Assert.Empty(herhaal.Indelingen);
        var herstel = await TeamFaseSynchronisatie.VerwerkAsync([eerste], [opgeslagen], [], null, DateTimeOffset.UtcNow);
        Assert.True(Assert.Single(herstel.Indelingen).Definitief);
    }

    private static TeamFaseWedstrijd Rij(int fase, long poule, string seizoen)
    {
        var datum = seizoen.Length > 0 ? December : (DateOnly?)null;
        var bron = new TeamFaseBron(1,2,seizoen,poule,$"0210 Onder 13 ({fase}e fase)","1e klasse","1",
            "Onder 13","Gemengd","VE",null,null,datum,datum,null,null);
        return new(bron,datum,null,Seizoen);
    }
}
