using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Planner.Shared.Teamrooster;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>#2032: filter, fasescheiding, samenvoegen van velduitkomsten en wedstrijdkeuze van het teamrooster.</summary>
public class TeamroosterRasterTests
{
    private static TeamRoosterDagDto Dag(string datum, string status = "vrij", bool voorstelbaar = false, int? fase = null,
        string? veldOordeel = null) => new()
        {
            Datum = datum,
            Status = status,
            Voorstelbaar = voorstelbaar,
            Fase = fase,
            Veld = veldOordeel is null ? null : new TeamRoosterVeldDto { Oordeel = veldOordeel, VeldNaam = "Veld 1" },
        };

    private static readonly TeamRoosterDagDto[] Dagen =
    [
        Dag("2026-10-03", "vrij", voorstelbaar: true),
        Dag("2026-10-10", "bezet"),
        Dag("2026-10-17", "vrij"),
        Dag("2026-10-24", "programma-onbekend"),
    ];

    [Fact]
    public void Filter_VoorstelbaarMetGekozenWedstrijd_ToontAlleenVoorstelbareDagen()
    {
        var uit = TeamroosterRaster.Filter(Dagen, alleenVoorstelbaar: true, alleenVrij: false, wedstrijdGekozen: true);

        uit.Select(d => d.Datum).Should().Equal("2026-10-03");
    }

    [Fact]
    public void Filter_VoorstelbaarZonderGekozenWedstrijd_ToontAlleDagen()
    {
        var uit = TeamroosterRaster.Filter(Dagen, alleenVoorstelbaar: true, alleenVrij: false, wedstrijdGekozen: false);

        uit.Should().HaveCount(4);
    }

    [Fact]
    public void Filter_FilterUit_HoudtNietVoorstelbareDagenBereikbaar()
    {
        var uit = TeamroosterRaster.Filter(Dagen, alleenVoorstelbaar: false, alleenVrij: false, wedstrijdGekozen: true);

        uit.Should().HaveCount(4);
    }

    [Fact]
    public void Filter_AlleenVrij_LaatBezetEnOnbekendWeg()
    {
        var uit = TeamroosterRaster.Filter(Dagen, alleenVoorstelbaar: false, alleenVrij: true, wedstrijdGekozen: true);

        uit.Select(d => d.Datum).Should().Equal("2026-10-03", "2026-10-17");
    }

    [Fact]
    public void Rijen_MarkeertDeFaseWissel_NietDeEersteRij()
    {
        var dagen = new[]
        {
            Dag("2026-10-03", fase: 1), Dag("2026-10-10", fase: 1), Dag("2026-11-07", fase: 2), Dag("2026-11-14", fase: 2),
        };

        var rijen = TeamroosterRaster.Rijen(dagen);

        rijen.Select(r => r.FaseScheiding).Should().Equal(null, null, 2, null);
    }

    [Fact]
    public void Rijen_ZonderFase_GeenScheiding()
    {
        var rijen = TeamroosterRaster.Rijen([Dag("2026-10-03"), Dag("2026-10-10")]);

        rijen.Should().OnlyContain(r => r.FaseScheiding == null);
    }

    [Fact]
    public void VoegVeldUitkomstenSamen_BehoudtEerderGecontroleerdeEnVultNieuweAan()
    {
        var bestaand = new[]
        {
            Dag("2026-10-03", veldOordeel: "slot"),
            Dag("2026-10-10", veldOordeel: "niet-gecontroleerd"),
            Dag("2026-10-17", veldOordeel: "niet-gecontroleerd"),
        };
        var nieuw = new[]
        {
            Dag("2026-10-03", veldOordeel: "niet-gecontroleerd"),
            Dag("2026-10-10", veldOordeel: "vol"),
            Dag("2026-10-17", veldOordeel: "voorlopig"),
        };

        var samen = TeamroosterRaster.VoegVeldUitkomstenSamen(bestaand, nieuw);

        samen.Select(d => d.Veld!.Oordeel).Should().Equal("slot", "vol", "voorlopig");
    }

    [Fact]
    public void VoegVeldUitkomstenSamen_ZonderNieuweUitkomsten_LaatHetRasterOngemoeid()
    {
        var bestaand = new[] { Dag("2026-10-03", veldOordeel: "niet-gecontroleerd") };

        var samen = TeamroosterRaster.VoegVeldUitkomstenSamen(bestaand, [Dag("2026-10-03")]);

        samen.Should().ContainSingle().Which.Veld!.Oordeel.Should().Be("niet-gecontroleerd");
    }

    [Theory]
    [InlineData("2026-10-03", "2026-10-03")]
    [InlineData(null, null)]
    public void VolgendeVeldVanaf_IsDeEersteDatumVanDeLijst(string? eerste, string? verwacht)
    {
        var lijst = eerste is null ? new List<string>() : new List<string> { eerste, "2026-10-10" };

        TeamroosterRaster.VolgendeVeldVanaf(lijst).Should().Be(verwacht);
    }

    [Fact]
    public void WedstrijdKeuzes_DoordeweekseWedstrijdNaastZaterdagwedstrijdenIsKiesbaarZonderCodeInDeUrl()
    {
        var antwoord = new TeamRoosterResponse
        {
            KiesbareWedstrijden =
            {
                new TeamRoosterWedstrijdDto { Wedstrijdcode = 3, Datum = "2026-10-17", Tegenstander = "ALLSTARS JO11-4", ThuisUit = "uit", Type = "competitie", Status = "gepland" },
                new TeamRoosterWedstrijdDto { Wedstrijdcode = 2, Datum = "2026-10-14", Tegenstander = "ALLSTARS JO11-2", ThuisUit = "thuis", Type = "beker", Status = "gepland" },
                new TeamRoosterWedstrijdDto { Wedstrijdcode = 1, Datum = "2026-10-10", Tegenstander = "ALLSTARS JO11-3", ThuisUit = "uit", Type = "competitie", Status = "afgelast" },
                new TeamRoosterWedstrijdDto { Wedstrijdcode = 2, Datum = "2026-10-14", Tegenstander = "ALLSTARS JO11-2", Type = "beker", Status = "gepland" },
            },
            GekozenWedstrijd = null,
        };

        var keuzes = TeamroosterRaster.WedstrijdKeuzes(antwoord);

        keuzes.Select(k => k.Wedstrijdcode).Should().Equal(1, 2, 3);
        keuzes[1].Datum.Should().Be("2026-10-14");
        keuzes[0].Label.Should().Contain("ALLSTARS JO11-3").And.Contain("afgelast");
    }

    [Fact]
    public void WedstrijdKeuzes_VoegtDeGekozenWedstrijdToeAlsDieOntbreekt()
    {
        var antwoord = new TeamRoosterResponse
        {
            KiesbareWedstrijden = { new TeamRoosterWedstrijdDto { Wedstrijdcode = 1, Datum = "2026-10-10", Tegenstander = "ALLSTARS JO11-3", Type = "competitie" } },
            GekozenWedstrijd = new TeamRoosterWedstrijdDto { Wedstrijdcode = 5, Datum = "2026-10-03", Tegenstander = "ALLSTARS JO11-5", Type = "competitie" },
        };

        TeamroosterRaster.WedstrijdKeuzes(antwoord).Select(k => k.Wedstrijdcode).Should().Equal(5, 1);
    }

    private static List<string> Datums(int aantal, int begin = 0) =>
        Enumerable.Range(begin, aantal).Select(i => new DateOnly(2026, 10, 3).AddDays(7 * i).ToString("yyyy-MM-dd")).ToList();

    /// <summary>Antwoord van de server voor een portie: alleen die portie krijgt een oordeel, de rest blijft "nog te controleren".</summary>
    private static TeamRoosterResponse Portie(List<string> alleDatums, string vanaf, int aantal = 8)
    {
        var start = alleDatums.IndexOf(vanaf);
        var gecontroleerd = alleDatums.Skip(start).Take(aantal).ToHashSet();
        var antwoord = new TeamRoosterResponse();
        foreach (var d in alleDatums)
            antwoord.Speeldagen.Add(Dag(d, veldOordeel: gecontroleerd.Contains(d) ? "slot" : "niet-gecontroleerd"));
        // De server onthoudt eerdere porties niet: alles buiten deze portie is voor hem nog te controleren.
        antwoord.VeldNogTeControleren = alleDatums.Where(d => !gecontroleerd.Contains(d)).ToList();
        return antwoord;
    }

    [Fact]
    public void VerwerkVeldPortie_DrieOpeenvolgendePortiesVanAchtBehoudenEerdereUitkomstenZonderHerhaling()
    {
        var alle = Datums(24);
        var eerste = Portie(alle, alle[0]);
        var dagen = eerste.Speeldagen.ToList();
        var rest = TeamroosterRaster.RestVeldDatums(eerste.VeldNogTeControleren, dagen);
        rest.Should().HaveCount(16);
        var gevraagd = new List<string>();

        while (TeamroosterRaster.VolgendeVeldVanaf(rest) is { } vanaf)
        {
            gevraagd.Add(vanaf);
            (dagen, rest) = TeamroosterRaster.VerwerkVeldPortie(dagen, Portie(alle, vanaf));
        }

        gevraagd.Should().Equal(alle[8], alle[16]);
        gevraagd.Should().OnlyHaveUniqueItems();
        rest.Should().BeEmpty("de knop verdwijnt als er niets meer rest");
        dagen.Should().HaveCount(24);
        dagen.Should().OnlyContain(d => d.Veld!.Oordeel == "slot", "eerdere uitkomsten blijven behouden");
    }

    [Fact]
    public void RestVeldDatums_TrektAlGecontroleerdeDatumsAfVanDeServerlijst()
    {
        var dagen = new[] { Dag("2026-10-03", veldOordeel: "vol"), Dag("2026-10-10", veldOordeel: "niet-gecontroleerd"), Dag("2026-10-17") };

        TeamroosterRaster.RestVeldDatums(["2026-10-17", "2026-10-03", "2026-10-10"], dagen)
            .Should().Equal("2026-10-10", "2026-10-17");
    }

    [Fact]
    public void FilterTeams_ZoektHoofdletterongevoeligOpDeelVanDeNaam()
    {
        var teams = new[]
        {
            new TeamKeuzeDto { TeamId = 1, Teamnaam = "ALLSTARS JO11-1" },
            new TeamKeuzeDto { TeamId = 2, Teamnaam = "ALLSTARS 1" },
        };

        TeamroosterRaster.FilterTeams(teams, "jo11").Select(t => t.TeamId).Should().Equal(1);
        TeamroosterRaster.FilterTeams(teams, "  ").Select(t => t.TeamId).Should().Equal(2, 1);
    }
}
