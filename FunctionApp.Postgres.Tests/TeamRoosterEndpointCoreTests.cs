using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using Planner.Shared.Teamrooster;
using Xunit;

namespace FunctionApp.Postgres.Tests;

/// <summary>De tier-onafhankelijke HTTP-vertaling van het teamrooster en de uitsluitingsregel (#2032); geen database nodig.</summary>
public class TeamRoosterEndpointCoreTests
{
    private static IQueryCollection Query(string query) => new QueryCollection(
        Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query));

    [Theory]
    [InlineData("?weergave=speeldagen", true)]
    [InlineData("?weergave=Speeldagen", true)]
    [InlineData("?weergave=iets", false)]
    [InlineData("?team=a", false)]
    public void IsSpeeldagenWeergave_HerkentAlleenDeWeergaveSpeeldagen(string query, bool verwacht)
        => TeamRoosterEndpointCore.IsSpeeldagenWeergave(Query(query)).Should().Be(verwacht);

    [Fact]
    public void LeesVraag_LeestAlleParametersEnGebruiktStandaardwaarden()
    {
        var (vraag, fout) = TeamRoosterEndpointCore.LeesVraag(
            Query("?teamId=12&team=JO13-1&wedstrijdcode=9830001&veldVanaf=2099-02-01&veldAantal=5"));

        fout.Should().BeNull();
        vraag.Should().Be(new TeamRoosterVraag(12, "JO13-1", 9830001, new DateOnly(2099, 2, 1), 5));

        var (standaard, _) = TeamRoosterEndpointCore.LeesVraag(Query("?team=JO13-1"));
        standaard.Should().Be(new TeamRoosterVraag(null, "JO13-1", null, null, TeamRoosterOrkestratie.StandaardVeldAantal));
    }

    [Theory]
    [InlineData("?weergave=speeldagen")]
    [InlineData("?teamId=abc")]
    [InlineData("?teamId=0")]
    [InlineData("?teamId=1&wedstrijdcode=x")]
    [InlineData("?teamId=1&veldVanaf=2099-2-1")]
    [InlineData("?teamId=1&veldVanaf=morgen")]
    [InlineData("?teamId=1&veldAantal=veel")]
    public void LeesVraag_OngeldigOfOntbrekend_Geeft400(string query)
    {
        var (vraag, fout) = TeamRoosterEndpointCore.LeesVraag(Query(query));

        vraag.Should().BeNull();
        fout.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public void Vertaal_GeeftDe404MeldingenEnAnderseen200()
    {
        var vraag = new TeamRoosterVraag(7, null);

        var onbekend = TeamRoosterEndpointCore.Vertaal(new TeamRoosterUitkomst(TeamRoosterUitkomstSoort.TeamNietGevonden, null, []), vraag);
        var geenSeizoen = TeamRoosterEndpointCore.Vertaal(new TeamRoosterUitkomst(TeamRoosterUitkomstSoort.GeenSeizoen, null, []), vraag);

        onbekend.Should().BeOfType<NotFoundObjectResult>();
        geenSeizoen.Should().BeOfType<NotFoundObjectResult>().Which.Value!.ToString().Should().Contain("geen seizoen");
    }

    private static readonly VeldInfo[] Velden = [new() { VeldNummer = 5, VeldNaam = "Veld 1" }, new() { VeldNummer = 6, VeldNaam = "Veld 2" }];
    private static readonly DateOnly Datum = new(2099, 1, 10);

    private static BestaandeWedstrijd Bezetting(long? code, int veld = 5, string tijd = "10:00", string naam = "Team - Vriend", DateOnly? datum = null) => new()
    {
        Datum = datum ?? Datum, AanvangsTijd = TimeOnly.Parse(tijd), VeldNummer = veld, Wedstrijd = naam, Wedstrijdcode = code,
    };

    private static RoosterWedstrijd Oefen(long? code, string? omschrijving = "Team - Vriend", string? veld = "Veld 1") => new(
        code, Datum, new TimeOnly(10, 0), ThuisUit.Thuis, "Vriend", WedstrijdSoort.Oefenwedstrijd, WedstrijdStatus.Gepland,
        null, null, null, veld, null, omschrijving, code is null);

    [Fact]
    public void IsDezeWedstrijd_MetCode_VergelijktAlleenDeCode()
    {
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(11), Oefen(11), Velden).Should().BeTrue();
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(111), Oefen(11), Velden).Should().BeFalse("nooit op tekst-contains: 11 is niet 111");
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null), Oefen(11), Velden).Should().BeFalse();
    }

    [Fact]
    public void IsDezeWedstrijd_ZonderCode_VergelijktDatumVeldTijdEnNaam()
    {
        var uit = Oefen(null);

        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null), uit, Velden).Should().BeTrue();
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null, naam: " team - vriend "), uit, Velden).Should().BeTrue("hoofdletters en spaties maken niet uit");
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null, veld: 6), uit, Velden).Should().BeFalse("ander veld");
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null, tijd: "10:15"), uit, Velden).Should().BeFalse("andere tijd");
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null, naam: "Ander - Vriend"), uit, Velden).Should().BeFalse("andere wedstrijd");
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null, datum: Datum.AddDays(7)), uit, Velden).Should().BeFalse("andere datum");
    }

    [Fact]
    public void IsDezeWedstrijd_ZonderCodeEnZonderVeldTijdOfNaam_SluitNietsUit()
    {
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null), Oefen(null, omschrijving: null), Velden).Should().BeFalse();
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null), Oefen(null, veld: null), Velden).Should().BeFalse();
        OefenwedstrijdUitsluiting.IsDezeWedstrijd(Bezetting(null), Oefen(null, veld: "Onbekend veld"), Velden).Should().BeFalse();
    }

    [Fact]
    public void Filter_ZonderUitsluiting_GeeftDezelfdeLijst()
    {
        var lijst = new List<BestaandeWedstrijd> { Bezetting(1), Bezetting(2) };

        OefenwedstrijdUitsluiting.Filter(lijst, null, Velden).Should().BeSameAs(lijst);
        OefenwedstrijdUitsluiting.Filter(lijst, Oefen(1), Velden).Select(b => b.Wedstrijdcode).Should().Equal(2L);
    }
}
