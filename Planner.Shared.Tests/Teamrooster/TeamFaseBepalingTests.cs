using Planner.Shared.Teamrooster;
using Xunit;

namespace Planner.Shared.Tests.Teamrooster;

public class TeamFaseBepalingTests
{
    private static readonly TeamFaseBron Basis = new(7, 123, "2026/2027", null, "Onder 13 (3e fase)", "1e klasse", null,
        "Onder 13", "gemengd", "VE", null, null, null, null, null, null);

    [Theory]
    [InlineData("0356 Onder 13 Zwaluwen Jeugd (1e fase)", "Hoofdklasse Zwaluwen Jeugd (1e fase)", "Onder 13", "A")]
    [InlineData("Onder 13 (2e fase)", "1e klasse (2e fase)", "Onder 13", "B")]
    [InlineData("MO17 (2e fase)", "Divisie 1 (2e fase)", "Onder 17 Meiden", "A")]
    [InlineData("MO17 (1e fase)", "Divisie 1", "Onder 17 Meiden", null)]
    [InlineData("Onder 13 (2e fase)", "Klasse 0", "Onder 13", null)]
    [InlineData("Vrouwen Zaterdag", "2e klasse", "Senioren Vrouwen", "A")]
    [InlineData("Mannen Zaterdag standaard", "4e klasse", "Senioren", "A")]
    [InlineData("Mannen Zaterdag reserve", "2e klasse", "Senioren", "A")]
    [InlineData("Mannen Zaterdag reserve", "3e klasse", "Senioren", "B")]
    [InlineData("Mannen Zaterdag", "3e klasse", "Senioren", null)]
    [InlineData("Mannen 35+ 7x7", "1e klasse", "Senioren", null)]
    [InlineData("Onder 23 (najaar)", "Divisie 4", "Senioren", "A")]
    [InlineData("Onder 10 (2e fase)", "Hoofdklasse", "Onder 10", "B")]
    public void Fallback_alleen_uit_herkende_seizoenstabel(string competitie, string klasse, string leeftijd, string? verwacht)
    {
        var bron = Basis with { Competitie = competitie, Klasse = klasse, Leeftijd = leeftijd };
        var resultaat = TeamFaseBepaling.Bepaal(bron, null);
        Assert.Equal(verwacht, resultaat.Categorie);
        Assert.Equal(verwacht is null ? "onbekend" : "knvb", resultaat.CategorieBron);
        Assert.Null(TeamFaseBepaling.Bepaal(bron with { Seizoen = "2027/2028" }, null).Categorie);
        Assert.Null(TeamFaseBepaling.Bepaal(bron with { Spelsoort = "FU" }, null).Categorie);
    }

    [Fact]
    public void Bewezen_categorie_gaat_voor_tabel_en_conflict_wordt_nooit_weggeredeneerd()
    {
        var bewijs = Basis with { CategorieMin = "A", CategorieMax = "A" };
        Assert.Equal("sportlink", TeamFaseBepaling.Bepaal(bewijs, null).CategorieBron);
        var conflict = TeamFaseBepaling.Bepaal(bewijs with { CategorieMax = "B" }, "KNVB district Oost");
        Assert.Equal("conflict", conflict.CategorieBron);
        Assert.Null(conflict.Categorie);
        Assert.Equal("Oost", conflict.KalenderRegio);
    }

    [Theory]
    [InlineData("KNVB district West I", "Onder 15", "Divisie 3", "West")]
    [InlineData("KNVB district West II", "Onder 15", "Divisie 3", "West")]
    [InlineData("KNVB district Zuid I", "Onder 15", "Divisie 3", "Zuid")]
    [InlineData("KNVB district Noord", "Onder 15", "Divisie 3", "Noord")]
    [InlineData("Landelijk", "Onder 13", "Divisie 2", "LandelijkJeugd")]
    [InlineData("Landelijk", "Onder 13", "Divisie 3", null)]
    [InlineData("Landelijk", "O23 Landelijk Onder 23 (najaar)", "Divisie 2", "Landelijk")]
    [InlineData(null, "O23 Landelijk Onder 23 (najaar)", "Divisie 1", "Landelijk")]
    [InlineData(null, "Onder 15", "Divisie 1", null)]
    [InlineData("82", "Onder 15", "Divisie 1", null)]
    public void Kalender_komt_uit_organisator_en_gedocumenteerde_doelgroep(string? district, string competitie, string klasse, string? kalender)
        => Assert.Equal(kalender, TeamFaseBepaling.Bepaal(Basis with { Competitie = competitie, Klasse = klasse }, district).KalenderRegio);

    [Fact]
    public void Publicatie_voor_eerste_duel_en_later_vrijgegeven_poule_delen_de_sleutel()
    {
        var publicatie = TeamFaseBepaling.Bepaal(Basis, null);
        var verrijkt = TeamFaseBepaling.Bepaal(Basis with { PouleCode = 16, Poule = "A" }, null);
        Assert.True(publicatie.Definitief);
        Assert.Equal(publicatie.DeelnameSleutel, verrijkt.DeelnameSleutel);
        Assert.False(TeamFaseBepaling.Bepaal(Basis with { Klasse = "1e klasse (concept)" }, null).Definitief);
    }

    [Fact]
    public void Actuele_fase_schuift_bij_publicatie_terwijl_historische_wedstrijd_fase_twee_houdt()
    {
        TeamFaseKandidaat Fase(int n, bool definitief = true) => new($"fase{n}", n, null, 100 + n, $"Onder 13 ({n}e fase)",
            "1e klasse", "01", definitief, null, null);
        var fase2 = Fase(2);
        var fase3 = Fase(3);
        var historie = new[] { Fase(1), fase2, fase3, Fase(4, false) };
        Assert.Equal(fase3, TeamFaseSelectie.Laatste(historie, f => f));
        Assert.Equal(fase2, TeamFaseSelectie.VoorWedstrijd(historie, f => f, 102, null, null, "1", new DateOnly(2026, 11, 1)));
        Assert.Null(TeamFaseSelectie.Laatste(historie.Append(fase3 with { PouleCode = 999 }), f => f));
        Assert.Null(TeamFaseSelectie.VoorWedstrijd(historie, f => f, 909, null, null, null, new DateOnly(2026, 11, 1)));
    }

    [Fact]
    public void Een_unieke_poulecode_blijft_herkenbaar_bij_een_andere_weergavenaam()
    {
        var datum = new DateOnly(2026, 11, 1);
        var fase = new TeamFaseKandidaat("fase2", 2, null, 102, "Onder 13", "1e klasse (2e fase)", "012", true, null, null);
        Assert.Equal(fase, TeamFaseSelectie.VoorWedstrijd([fase], f => f, 102, null, "1e Klasse", "12", datum));
        var correctie = fase with { Klasse = "Hoofdklasse" };
        Assert.Null(TeamFaseSelectie.VoorWedstrijd([fase, correctie], f => f, 102, null, null, "12", datum));
        Assert.Equal(correctie, TeamFaseSelectie.VoorWedstrijd([fase, correctie], f => f, 102, null, "Hoofdklasse", "12", datum));
    }

    [Fact]
    public void Tegenspraak_in_nieuwste_fase_maakt_oude_fase_geen_actuele_indeling()
    {
        var oude = new TeamFaseKandidaat("fase2", 2, null, 102, "Onder 13", "1e klasse", "12", true, null, null);
        var conflict = oude with { DeelnameSleutel = "fase3", Fase = 3, Definitief = false, ControleNodig = true };
        Assert.Null(TeamFaseSelectie.Laatste([oude, conflict], f => f));
        Assert.Equal(oude, TeamFaseSelectie.Laatste([oude, conflict with { ControleNodig = false }], f => f));
    }
}
