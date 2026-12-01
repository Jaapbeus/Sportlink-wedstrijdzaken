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
