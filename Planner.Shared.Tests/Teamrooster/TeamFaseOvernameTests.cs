using Planner.Shared.Teamrooster;
using Xunit;

namespace Planner.Shared.Tests.Teamrooster;

public class TeamFaseOvernameTests
{
    private static TeamKenmerkDto Team() => new()
    {
        TeamId = 4, Categorie = "B", KalenderRegio = "Oost",
        ActieveIndeling = new() { Definitief = true, DeelnameSleutel = new string('A', 64), Versie = 1,
            Categorie = "B", CategorieBron = "sportlink", KalenderRegio = "Oost", RegioBron = "sportlink" }
    };

    [Fact]
    public void Latere_handmatige_keuze_blijft_beschermd_ook_als_de_waarde_gelijk_bleef()
    {
        var team = Team();
        var rij = TeamFaseOvername.Voorstel(team)!;
        team.CategorieKeuze = "handmatig";
        Assert.Null(TeamFaseOvername.Controleer(new("2026/2027", [rij]), [team]));
        Assert.Null(TeamFaseOvername.Voorstel(team)!.Categorie);
        Assert.Equal("Oost", TeamFaseOvername.Voorstel(team)!.KalenderRegio);
    }

    [Fact]
    public void Deelkeuze_herhalen_en_verouderd_bronbewijs()
    {
        var team = Team();
        var rij = TeamFaseOvername.Voorstel(team)! with { KalenderRegio = null };
        var aanvraag = new TeamFaseOvernameAanvraag("2026/2027", [rij]);
        Assert.True(TeamFaseOvername.IsGeldig(aanvraag));
        Assert.Equal(rij, Assert.Single(TeamFaseOvername.Controleer(aanvraag, [team])!));
        team.CategorieKeuze = "sportlink";
        Assert.Empty(TeamFaseOvername.Controleer(aanvraag, [team])!);
        team.ActieveIndeling!.Versie++;
        Assert.Null(TeamFaseOvername.Controleer(aanvraag, [team]));
    }
}
