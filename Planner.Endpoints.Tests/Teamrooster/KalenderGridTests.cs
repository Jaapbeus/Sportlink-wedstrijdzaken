using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

public class KalenderGridTests
{
    private const string Spoor = "senioren-b-schema12";
    private static readonly DateOnly Speeldatum = new(2026, 12, 19);
    private static readonly SeizoenPeriode Vorig = new("2025/2026", new(2025, 7, 1), new(2026, 6, 30));

    [Fact]
    public async Task VergelijktEenSpoorVoorMeerdereTeamsMetDeTweeKalenderbronnen()
    {
        var poort = new FakeTeamRoosterPoort { Seizoenen = [Vorig, Seizoen] };
        var antwoord = await KalenderGridEndpointCore.LeesAsync(poort, null, Vandaag,
            s =>
            {
                Assert.Equal(Seizoen.Naam, s);
                return Task.FromResult<List<TeamKenmerkDto>>([Team(5), Team(6, "Oost"), Team(7)]);
            },
            () => Task.FromResult<List<KalenderTeamPoule>>([Poule(5), Poule(6), Poule(7)]),
            s =>
            {
                Assert.Equal(Seizoen.Naam, s);
                return Task.FromResult<List<KalenderBronRij>>([
                    new("West", Spoor, "gecontroleerd", null, Speeldatum, "Vrij", null),
                    new("Oost", Spoor, "gecontroleerd", null, Speeldatum, "InhaalOfBeker", null),
                    new("West", "junioren-b", "concept", null, Speeldatum, "Competitie", 2),
                    new("West", "pupillen", "alleen-startdatum", Speeldatum, null, null, null)]);
            });
        var grid = Assert.IsType<KalenderGridDto>(Assert.IsType<OkObjectResult>(antwoord).Value);
        Assert.Equal(Seizoen.Naam, grid.Seizoen);
        Assert.Equal([Seizoen.Naam, Vorig.Naam], grid.Seizoenen);
        Assert.Equal(["West", "Oost", "West"], grid.Teams.Select(t => t.Regio));
        Assert.All(grid.Teams, t => Assert.Equal(Spoor, t.Spoor));
        var paar = grid.Kolommen.Where(k => k.Spoor == Spoor).ToList();
        Assert.Equal(["West", "Oost"], paar.Select(k => k.Regio));
        Assert.Equal(["Vrij", "InhaalOfBeker"], paar.Select(k => Assert.Single(k.Dagen).Dagtype));
        Assert.All(paar, k => Assert.Equal(Speeldatum, k.Dagen[0].Datum));
        Assert.Contains("veld-west-2026-2027.pdf", paar[0].PdfUrl);
        Assert.Contains("veld-oost-2026-2027.pdf", paar[1].PdfUrl);
        Assert.Equal(2, grid.Kolommen.Single(k => k.Regio == "West" && k.Spoor == "junioren-b").Dagen.Single().Fase);
        var ontbreekt = grid.Kolommen.Single(k => k.Regio == "Oost" && k.Spoor == "junioren-b");
        Assert.Empty(ontbreekt.Dagen);
        Assert.Equal("ontbreekt", ontbreekt.Status);
        Assert.Equal(Speeldatum, grid.Kolommen.Single(k => k.Regio == "West" && k.Spoor == "pupillen").Startdatum);
    }

    [Theory]
    [InlineData("2025/2026", "veld-noord-oost-2025-2026.pdf", "veld-west-2025-2026.pdf")]
    [InlineData("2099/2100", null, null)]
    public async Task AnderSeizoen_HoudtEigenRegioEnBronEnNeemtGeenActuelePouleOver(string seizoen, string? oost, string? west)
    {
        var poort = new FakeTeamRoosterPoort { Seizoenen = [Vorig, Seizoen, new("2099/2100", new(2099, 7, 1), new(2100, 6, 30))] };
        var antwoord = await KalenderGridEndpointCore.LeesAsync(poort, seizoen, Vandaag,
            s => Task.FromResult<List<TeamKenmerkDto>>([Team(6, s == seizoen ? "Oost" : "West")]),
            () => throw new InvalidOperationException("Actuele poule werd opgevraagd voor een ander seizoen."),
            _ => Task.FromResult<List<KalenderBronRij>>([]));
        var grid = Assert.IsType<KalenderGridDto>(Assert.IsType<OkObjectResult>(antwoord).Value);
        Assert.Null(Assert.Single(grid.Teams).Spoor);
        var gekozen = grid.Kolommen.Single(k => k.Regio == "Oost" && k.Spoor is null);
        var vergelijking = grid.Kolommen.Single(k => k.Regio == "West" && k.Spoor == Spoor);
        if (oost is null) Assert.Null(gekozen.PdfUrl); else Assert.Contains(oost, gekozen.PdfUrl);
        if (west is null) Assert.Null(vergelijking.PdfUrl); else Assert.Contains(west, vergelijking.PdfUrl);
        Assert.All(grid.Kolommen, k => Assert.Empty(k.Dagen));
    }

    [Fact]
    public void AmbigueSchrijfwijzeOfPouleGeeftGeenGegoktTeamspoor()
    {
        var namen = new (int, string)[] { (5, "ALLSTARS 5"), (5, "5"), (6, "5"), (6, "ALLSTARS 6") };
        var poules = KalenderGrid.KoppelPoules(namen, [
            ("5", 10, "Regulier", null, null, 14),
            (" ALLSTARS 6 ", 11, "regulier", null, null, 12),
            ("allstars 6", 12, "regulier", null, null, 14),
            ("ALLSTARS 5", 13, "beker", null, null, 12)]);
        Assert.Equal(2, poules.Count);
        Assert.All(poules, p => Assert.Equal(6, p.TeamId));
        var teams = KalenderGrid.Teams([Team(5), Team(6), Team(7)], null, [.. poules, Poule(7) with { Speelschema = 8 }]);
        Assert.All(teams, t => { Assert.Null(t.Spoor); Assert.Null(t.Regio); });
    }

    [Theory]
    [InlineData("JO11", "pupillen")]
    [InlineData("JO19", "junioren-b")]
    [InlineData("MO15", "meiden")]
    [InlineData("JO23", "o23-b")]
    public void JeugdspoorIsOokZonderEenduidigePouleHerkenbaarInHetLopendeSeizoen(string leeftijd, string spoor)
    {
        var team = Team(5);
        team.LeeftijdsCategorie = leeftijd;
        Assert.Equal(spoor, KalenderGrid.Teams([team], "West", [])[0].Spoor);
        Assert.Equal(spoor, KalenderGrid.Teams([team], "West", [Poule(5), Poule(5) with { Poulecode = 14 }])[0].Spoor);
        Assert.Null(KalenderGrid.Teams([team], "West", null)[0].Spoor);
    }

    [Fact]
    public void TegenstrijdigeJeugdsporenBlijvenOnbekend()
    {
        var team = Team(5);
        team.LeeftijdsCategorie = "JO19";
        team.Categorie = "A";
        var poules = new[] { Poule(5), Poule(5) with { Poulecode = 13, Competitie = "Divisie" } };
        Assert.Null(KalenderGrid.Teams([team], "West", poules)[0].Spoor);
    }

    [Theory]
    [InlineData("sportlink", "sportlink", "junioren-a-divisie", "LandelijkJeugd")]
    [InlineData("handmatig", "sportlink", "junioren-b", "LandelijkJeugd")]
    [InlineData("sportlink", "handmatig", "junioren-a-divisie", "Oost")]
    [InlineData("sportlink", "clubstandaard", "junioren-a-divisie", "West")]
    public void LaatsteIndelingEnAfzonderlijkeSeizoenskeuzesBepalenHetTeamspoor(
        string categorieKeuze, string regioKeuze, string spoor, string regio)
    {
        var team = Team(5, "Oost");
        team.CategorieKeuze = categorieKeuze;
        team.RegioKeuze = regioKeuze;
        team.Historie = [Fase(1, 21, "Onder 19", "1e klasse"), Fase(2, 22, "Onder 19", "Divisie 3")];
        var gridTeam = Assert.Single(KalenderGrid.Teams([team], "West", [Poule(5) with { Poulecode = 21 }]));
        Assert.Equal(spoor, gridTeam.Spoor);
        Assert.Equal(regio, gridTeam.Regio);
    }

    [Theory]
    [InlineData("regulier", 22, 14, "senioren-a-schema14")]
    [InlineData("regulier", 25, 14, null)]
    [InlineData("beker", 22, 14, null)]
    public void SeniorenschemaHoortBijDeGeselecteerdeRegulierePoule(
        string soort, long code, int schema, string? verwacht)
    {
        var team = Team(5);
        team.CategorieKeuze = "sportlink";
        team.Historie = [Fase(1, 21, "Mannen", "2e klasse"), Fase(2, 22, "Mannen", "1e klasse")];
        var poules = new[] { Poule(5) with { Poulecode = 21 },
            Poule(5) with { Competitiesoort = soort, Poulecode = code, Speelschema = schema } };
        Assert.Equal(verwacht, Assert.Single(KalenderGrid.Teams([team], "West", poules)).Spoor);
        Assert.Null(Assert.Single(KalenderGrid.Teams([team], "West", null)).Spoor);
    }

    [Fact]
    public void TegenstrijdigeSchemasVanDezelfdeSeniorenpouleBlijvenOnbekend()
    {
        var team = Team(5);
        team.Historie = [Fase(1, 12, "Mannen", "1e klasse")];
        var poules = new[] { Poule(5), Poule(5) with { Speelschema = 14 } };
        Assert.Null(Assert.Single(KalenderGrid.Teams([team], "West", poules)).Spoor);
    }

    [Fact]
    public void ConflictInDeNieuwsteFaseKanGeenEerdereIndelingOfClubregioOvernemen()
    {
        var team = Team(5, "Oost");
        team.CategorieKeuze = team.RegioKeuze = "sportlink";
        var conflict = Fase(2, 22, "Onder 19", "Hoofdklasse");
        conflict.Definitief = false;
        conflict.CategorieBron = "conflict";
        team.Historie = [Fase(1, 21, "Onder 19", "Divisie 3"), conflict];
        var gridTeam = Assert.Single(KalenderGrid.Teams([team], "West", [Poule(5) with { Poulecode = 21 }]));
        Assert.Null(gridTeam.Regio);
        Assert.Null(gridTeam.Spoor);
    }

    [Theory]
    [InlineData("JO19", null)]
    [InlineData("JO11", "pupillen")]
    public void SportlinkVolgenZonderBewijsHoudtAlleenCategorieOnafhankelijkSpoor(string leeftijd, string? spoor)
    {
        var team = Team(5, "Oost");
        team.LeeftijdsCategorie = leeftijd;
        team.CategorieKeuze = team.RegioKeuze = "sportlink";
        var gridTeam = Assert.Single(KalenderGrid.Teams([team], "West", []));
        Assert.Null(gridTeam.Regio);
        Assert.Equal(spoor, gridTeam.Spoor);
    }

    [Fact]
    public void BestaandTeamZonderIndelingOfKeuzeBehoudtHetStandaardspoor()
    {
        var team = Team(5);
        team.Categorie = null;
        team.LeeftijdsCategorie = "JO19";
        var gridTeam = Assert.Single(KalenderGrid.Teams([team], "West", []));
        Assert.Equal("West", gridTeam.Regio);
        Assert.Equal("junioren-b", gridTeam.Spoor);
    }

    [Theory]
    [InlineData("Onder 17 (2e fase)", "junioren-a-divisie")]
    [InlineData("2e fase", null)]
    public async Task ArchiefseizoenGebruiktAlleenDeBijbehorendeIndelingAlsLeeftijdsbewijs(string competitie, string? spoor)
    {
        var poort = new FakeTeamRoosterPoort { Seizoenen = [Vorig, Seizoen] };
        var team = Team(5);
        team.LeeftijdsCategorie = "JO11";
        team.CategorieKeuze = "sportlink";
        team.Historie = [Fase(2, 22, competitie, "Divisie 3")];
        var antwoord = await KalenderGridEndpointCore.LeesAsync(poort, Vorig.Naam, Vandaag, s =>
            {
                Assert.Equal(Vorig.Naam, s);
                return Task.FromResult<List<TeamKenmerkDto>>([team]);
            }, () => throw new InvalidOperationException("De actuele poule hoort niet bij het archiefseizoen."),
            _ => Task.FromResult<List<KalenderBronRij>>([]));
        var grid = Assert.IsType<KalenderGridDto>(Assert.IsType<OkObjectResult>(antwoord).Value);
        var gridTeam = Assert.Single(grid.Teams);
        Assert.Equal("LandelijkJeugd", gridTeam.Regio);
        Assert.Equal(spoor, gridTeam.Spoor);
    }

    [Fact]
    public async Task AlleenHistorie_BegintMetLaatsteArchiefseizoen()
    {
        var poort = new FakeTeamRoosterPoort { Seizoenen = [Vorig] };
        var antwoord = await KalenderGridEndpointCore.LeesAsync(poort, null, Vandaag,
            _ => Task.FromResult<List<TeamKenmerkDto>>([]), () => throw new InvalidOperationException(),
            _ => Task.FromResult<List<KalenderBronRij>>([]));
        var grid = Assert.IsType<KalenderGridDto>(Assert.IsType<OkObjectResult>(antwoord).Value);
        Assert.Equal(Vorig.Naam, grid.Seizoen);
        Assert.All(grid.Kolommen, k => Assert.Contains("2025-2026", k.PdfUrl));
    }

    [Fact]
    public async Task OnbekendClubseizoenLeestGeenTeamOfKalendergegevens()
    {
        var antwoord = await KalenderGridEndpointCore.LeesAsync(new FakeTeamRoosterPoort(), "2050/2051", Vandaag,
            _ => throw new InvalidOperationException(), () => throw new InvalidOperationException(), _ => throw new InvalidOperationException());
        Assert.IsType<BadRequestObjectResult>(antwoord);
    }

    private static TeamKenmerkDto Team(int id, string? regio = null) =>
        new() { TeamId = id, Teamnaam = $"ALLSTARS {id}", Categorie = "B", LeeftijdsCategorie = "Senioren", KalenderRegio = regio };

    private static KalenderTeamPoule Poule(int id) => new(id, 12, "regulier", null, null, 12);

    private static TeamFaseIndelingDto Fase(int fase, long pouleCode, string competitie, string klasse) => new()
    {
        DeelnameSleutel = $"fase-{fase}", Fase = fase, PouleCode = pouleCode, Competitie = competitie, Klasse = klasse,
        Categorie = "A", CategorieBron = "sportlink", KalenderRegio = "LandelijkJeugd", RegioBron = "sportlink", Definitief = true
    };
}
