using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

public class TeamFaseKenmerkenTests
{
    private static TeamFaseIndelingDto Fase(int fase, string categorie, string? regio) => new()
    {
        DeelnameSleutel = $"fase{fase}", Versie = 1, PouleCode = fase, Competitie = $"Onder 13 ({fase}e fase)",
        Klasse = "Hoofdklasse", Fase = fase, Categorie = categorie, CategorieBron = "sportlink",
        KalenderRegio = regio, RegioBron = regio is null ? "onbekend" : "sportlink",
        Definitief = true, GeldigVanafUtc = Nu.AddDays(-40)
    };

    [Fact]
    public void Actueel_ToontEerdereKeuzeEnGevondenWaarden_ApartPerVeld()
    {
        var team = new TeamKenmerkDto { Categorie = "A", RegioKeuze = "sportlink", Historie = [Fase(2, "B", null)] };
        TeamFaseKenmerkbeleid.BepaalActueel(team, "West");
        team.CategorieKeuze.Should().BeNull();
        team.EffectieveCategorie.Should().Be("A");
        team.ActieveIndeling!.Categorie.Should().Be("B");
        team.CategorieBron.Should().Be("handmatig");
        team.EffectieveRegio.Should().BeNull();
        team.TeControleren.Should().BeTrue();

        team.CategorieKeuze = "sportlink";
        team.RegioKeuze = "clubstandaard";
        TeamFaseKenmerkbeleid.BepaalActueel(team, "West");
        team.EffectieveCategorie.Should().Be("B");
        team.EffectieveRegio.Should().Be("West");
    }

    [Theory]
    [InlineData(null, null, null, "West", "clubstandaard")]
    [InlineData(null, null, "onbekend", "West", "clubstandaard")]
    [InlineData(null, null, "sportlink", "Oost", "sportlink")]
    [InlineData(null, null, "knvb", "Oost", "knvb")]
    [InlineData(null, "Noord", "sportlink", "Noord", "handmatig")]
    [InlineData("clubstandaard", null, "sportlink", "West", "clubstandaard")]
    [InlineData("sportlink", null, "onbekend", null, "onbekend")]
    public void Kalender_VolgtEigenIndelingOfExplicieteKeuze(string? keuze, string? handmatig,
        string? bron, string? verwacht, string verwachteBron)
    {
        var fase = Fase(2, "B", "Oost");
        fase.RegioBron = bron;
        var team = new TeamKenmerkDto { RegioKeuze = keuze, KalenderRegio = handmatig,
            Historie = bron is null ? [] : [fase] };
        TeamFaseKenmerkbeleid.BepaalActueel(team, "West");
        team.EffectieveRegio.Should().Be(verwacht);
        team.RegioBron.Should().Be(verwachteBron);
        team.TeControleren.Should().Be(bron is null or "onbekend" || verwacht != "Oost");
        team.RegioKeuze.Should().Be(keuze);
    }

    [Theory]
    [InlineData("clubstandaard", null, null, null)]
    [InlineData(null, "A", null, null)]
    [InlineData("handmatig", null, null, null)]
    [InlineData("sportlink", "A", null, null)]
    [InlineData(null, null, "handmatig", "onbekend")]
    [InlineData(null, null, "clubstandaard", "Oost")]
    public async Task AlleenGeldigeKeuzesWordenOpgeslagen(string? catKeuze, string? categorie, string? regioKeuze, string? regio)
    {
        var aanvraag = new TeamFaseKeuzeAanvraag { Seizoen = Seizoen.Naam, CategorieKeuze = catKeuze,
            Categorie = categorie, RegioKeuze = regioKeuze, KalenderRegio = regio };
        var antwoord = await TeamFaseKenmerken.ZetKeuzeAsync(aanvraag, 7, () => throw new InvalidOperationException(),
            (_, _) => throw new InvalidOperationException());
        antwoord.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task WedstrijdHoudtEigenFaseEnHistorischeVersie_OokNaPublicatieVolgendeFase()
    {
        var oorspronkelijk = Fase(2, "B", "Oost");
        oorspronkelijk.Vervangen = true;
        var correctie = Fase(2, "A", "West");
        correctie.Versie = 2;
        correctie.GeldigVanafUtc = Nu.AddMonths(1);
        var derde = Fase(3, "A", "West");
        derde.Klasse = "1e klasse";
        var team = new TeamKenmerkDto { Historie = [derde, correctie, oorspronkelijk] };
        var poort = new FakeTeamRoosterPoort
        {
            Team = new(7, "ALLSTARS JO13-1", "Onder 13", null), TeamKenmerk = (_, _) => team,
            Wedstrijden = [Wedstrijd(Gekozen, GekozenCode, competitie: null, klasse: null) with { PouleCode = 2 }]
        };
        var actueel = await TeamRoosterOrkestratie.HaalOpAsync(poort, Vraag(code: null), Vandaag, Nu);
        actueel.Resultaat!.Regio.Should().Be("West");
        team.ActieveIndeling!.Klasse.Should().Be("1e klasse");
        var bijWedstrijd = await TeamRoosterOrkestratie.HaalOpAsync(poort, Vraag(), Vandaag, Nu);
        bijWedstrijd.Resultaat!.Categorie.Should().Be(TeamCategorie.B);
        bijWedstrijd.Resultaat.CategorieBron.Should().Be(CategorieBron.Sportlink);
        bijWedstrijd.Resultaat.Fase?.Fase.Should().Be(2);
        bijWedstrijd.Resultaat.Regio.Should().Be("Oost");
        team.ActieveIndeling!.Klasse.Should().Be("Hoofdklasse");
    }

    [Fact]
    public async Task WedstrijdInTweeSeizoenen_GeeftConflictZonderKalenderkeuze()
    {
        var poort = new FakeTeamRoosterPoort { Wedstrijden = Programma() };
        poort.Seizoenen.Add(new("2025/2026", D("2025-07-01"), Gekozen));
        var vraag = Vraag();
        var resultaat = await TeamRoosterOrkestratie.HaalOpAsync(poort, vraag, Vandaag, Nu);
        resultaat.Soort.Should().Be(TeamRoosterUitkomstSoort.WedstrijdNietEenduidig);
        TeamRoosterEndpointCore.Vertaal(resultaat, vraag).Should().BeOfType<ConflictObjectResult>();
        poort.KalenderVragen.Should().BeEmpty();
    }

    [Fact]
    public void EenIngetrokkenIndelingGeldtNietVoorEenWedstrijdNaDeCorrectie()
    {
        var oud = Fase(2, "A", "West");
        oud.Vervangen = true;
        oud.GeldigTotUtc = Nu;
        var wedstrijd = Wedstrijd(Gekozen, GekozenCode, competitie: null, klasse: null) with { PouleCode = 2 };
        TeamFaseKenmerkbeleid.VoorRooster(new() { Historie = [oud] }, GekozenCode, wedstrijd).Should().BeNull();
    }

    [Fact]
    public async Task OnbewezenRegioInVolgmodus_GeeftGeenRechtstreekseVoorstellenOfClubkalender()
    {
        var poort = new FakeTeamRoosterPoort
        {
            Wedstrijden = [Wedstrijd(Gekozen, GekozenCode, competitie: null, klasse: null) with { PouleCode = 2 }],
            TeamKenmerk = (_, _) => new TeamKenmerkDto { RegioKeuze = "sportlink", Historie = [Fase(2, "B", null)] }
        };
        var antwoord = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(poort, Vraag(), Vandaag, Nu, 3, 10, true);
        antwoord.Resultaat!.CategorieIsStandaard.Should().BeFalse();
        antwoord.Resultaat.Regio.Should().BeNull();
        antwoord.Voorstellen.Should().BeEmpty();
        poort.KalenderVragen.Should().BeEmpty();
    }
}
