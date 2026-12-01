using System.Text.Json;
using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Planner.Shared.Teamrooster;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>#2032: labels en presentatieregels van het teamrooster, plus de JSON-vorm van het antwoord.</summary>
public class TeamroosterWeergaveTests
{
    [Theory]
    [InlineData(null, true, "B (standaard)")]
    [InlineData("B", true, "B (standaard)")]
    [InlineData("B", false, "B")]
    [InlineData("a", false, "A")]
    [InlineData(null, false, "B (standaard)")]
    public void CategorieTekst_ToontStandaardBAlsLabel(string? categorie, bool standaard, string verwacht)
    {
        TeamroosterWeergave.CategorieTekst(categorie, standaard).Should().Be(verwacht);
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData(" a ", true)]
    [InlineData("B", false)]
    [InlineData(null, false)]
    public void SnipperdagUitgeschakeld_AlleenVoorCategorieA(string? categorie, bool verwacht)
        => TeamroosterWeergave.SnipperdagUitgeschakeld(categorie).Should().Be(verwacht);

    [Fact]
    public void VeldTekst_Slot_ToontNaamEnTijdMetAfwijkingEnOefenwedstrijd()
    {
        var v = TeamroosterWeergave.VeldTekst(new TeamRoosterVeldDto
        {
            Oordeel = "slot", VeldNaam = "Veld 2", AanvangsTijd = "09:30",
            AfwijkendVanGebruikelijk = true, MogelijkAlsOefenwedstrijdWijkt = true,
        });

        v.Hoofd.Should().Be("Veld 2 · 09:30");
        v.Notities.Should().Contain(n => n.Contains("wijkt af van de gebruikelijke"))
            .And.Contain("Mogelijk als de oefenwedstrijd wijkt");
    }

    [Fact]
    public void VeldTekst_Voorlopig_EnUitwedstrijd_HebbenHunNotitie()
    {
        TeamroosterWeergave.VeldTekst(new TeamRoosterVeldDto { Oordeel = "voorlopig", VeldNaam = "Veld 1", AanvangsTijd = "10:00" })
            .Notities.Should().Contain("Voorlopig");
        TeamroosterWeergave.VeldTekst(new TeamRoosterVeldDto { Oordeel = "uitwedstrijd" })
            .Notities.Should().Contain("De thuisclub bevestigt veld en tijd");
    }

    [Fact]
    public void VeldTekst_OnbekendOfLeeg_ClaimtNiets()
    {
        TeamroosterWeergave.VeldTekst(null).Hoofd.Should().Be("–");
        TeamroosterWeergave.VeldTekst(new TeamRoosterVeldDto { Oordeel = "niet-gecontroleerd" }).Hoofd
            .Should().Be("Veld nog niet gecontroleerd");
    }

    [Fact]
    public void DagStatusTekst_MarkeertVrijDuidelijk()
    {
        TeamroosterWeergave.DagStatusTekst(new TeamRoosterDagDto { Status = "vrij" }).Should().Be("VRIJ");
        TeamroosterWeergave.DagStatusTekst(new TeamRoosterDagDto { Status = "programma-onbekend" }).Should().Be("Programma onbekend");
        TeamroosterWeergave.DagStatusTekst(new TeamRoosterDagDto { Status = "bezet" }).Should().Be("Bezet");
    }

    [Fact]
    public void WedstrijdTekst_ToontRichtingTegenstanderTijdVeldEnCompetitie()
    {
        var tekst = TeamroosterWeergave.WedstrijdTekst(new TeamRoosterWedstrijdDto
        {
            ThuisUit = "uit", Tegenstander = "ALLSTARS JO11-2", AanvangsTijd = "14:30", Veld = "Veld 3",
            Type = "competitie", Competitie = "1e klasse", Status = "gepland",
        });

        tekst.Should().Be("Uit bij ALLSTARS JO11-2 · 14:30 · Veld 3 · 1e klasse");
    }

    [Theory]
    [InlineData("2026-10-03", "za 3 okt 2026")]
    [InlineData("niet-een-datum", "niet-een-datum")]
    public void DatumTekst_FormatteertOfLaatOngewijzigd(string invoer, string verwacht)
    {
        TeamroosterWeergave.DatumTekst(invoer).Should().Be(verwacht);
    }

    [Fact]
    public void BijgewerktTekst_ToontLokaleTijd_EnEenMeldingZonderDekking()
    {
        var utc = new DateTimeOffset(2026, 10, 3, 8, 30, 0, TimeSpan.Zero);
        var cet = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), "test", "test");

        TeamroosterWeergave.BijgewerktTekst(utc, cet).Should().Be("3 okt 2026 10:30");
        TeamroosterWeergave.BijgewerktTekst(null).Should().Contain("48 uur");
    }

    [Fact]
    public void AkkoordTekst_KentDeVierWaarden()
    {
        TeamroosterWeergave.AkkoordTekst("tegenstander").Should().Be("Akkoord tegenstander");
        TeamroosterWeergave.AkkoordTekst("melden-bij-knvb").Should().Be("Melden bij de KNVB");
    }

    [Fact]
    public void Antwoord_DeserialiseertDeCamelCaseJsonVanDeServer()
    {
        const string json = """
            {"team":"ALLSTARS JO11-1","teamId":7,"seizoen":"2026/2027","speeldag":"zaterdag","categorie":"B",
             "categorieIsStandaard":true,"kalenderstatus":"gecontroleerd","situatie":"verplaatsen","fase":1,
             "dekkingBijgewerktOp":"2026-10-03T08:30:00Z","melding":null,
             "snipperdag":{"inAanmerking":true,"gebruikt":false,"seizoensGrens":"2027-03-06","aanvraagDeadline":"2026-10-06","melding":"x"},
             "speeldagen":[{"datum":"2026-10-03","doordeweeks":false,"status":"vrij","wedstrijden":[],"heeftOefenwedstrijd":false,
               "veld":{"oordeel":"slot","veldNaam":"Veld 1","aanvangsTijd":"09:30","afwijkendVanGebruikelijk":false,"mogelijkAlsOefenwedstrijdWijkt":false},
               "knvb":{"oordeel":"past","wieBeslist":"clubs","akkoordNodig":["tegenstander"],"uitersteDatum":"2026-10-01","isInhaaldag":false},
               "voorstelbaar":true,"rang":1}],
             "afgelastZonderNieuweDatum":[{"wedstrijdcode":12345,"datum":"2026-09-26","aanvangsTijd":"10:00","thuisUit":"thuis","tegenstander":"ALLSTARS JO11-2","type":"competitie","status":"afgelast","zelfGepland":false}],
             "gestaakt":[],"veldNogTeControleren":["2026-10-10"]}
            """;

        var antwoord = JsonSerializer.Deserialize<TeamRoosterResponse>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        antwoord.TeamId.Should().Be(7);
        antwoord.CategorieIsStandaard.Should().BeTrue();
        antwoord.DekkingBijgewerktOp.Should().Be(new DateTimeOffset(2026, 10, 3, 8, 30, 0, TimeSpan.Zero));
        antwoord.Snipperdag!.InAanmerking.Should().BeTrue();
        antwoord.Speeldagen.Should().ContainSingle();
        antwoord.Speeldagen[0].Veld!.Oordeel.Should().Be("slot");
        antwoord.Speeldagen[0].Knvb!.AkkoordNodig.Should().Equal("tegenstander");
        antwoord.Speeldagen[0].Rang.Should().Be(1);
        antwoord.AfgelastZonderNieuweDatum[0].Wedstrijdcode.Should().Be(12345);
        antwoord.VeldNogTeControleren.Should().Equal("2026-10-10");
    }
}
