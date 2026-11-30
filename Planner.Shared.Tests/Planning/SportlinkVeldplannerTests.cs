using AwesomeAssertions;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Planning;
using Xunit;

namespace Planner.Shared.Tests.Planning;

public class SportlinkVeldplannerTests
{
    // Fictieve data in de vorm van de echte respons (#1563): geen echte teams, ID's of locaties.
    private const string Json = """
    { "ScheduledMatches": [
      { "Duration": 60, "Interval": 15, "StartUpInterval": 0, "FollowUpInterval": 0, "StartTimeAsString": "09:00", "PublicMatchId": "M1",
        "Field": { "FieldName": "veld 2", "FieldSize": 0.5, "FieldOffsetDescription": "B" },
        "Teams": { "Home": { "TeamName": "Thuis O11-1" }, "Away": { "TeamName": "Uit O11-1" } } },
      { "Duration": 90, "Interval": 15, "StartUpInterval": 0, "FollowUpInterval": 5, "StartTimeAsString": "14:00", "PublicMatchId": "M2",
        "Field": { "FieldName": "veld 1", "FieldSize": 1, "FieldOffsetDescription": "A" },
        "Teams": { "Home": { "TeamName": "Thuis 1" }, "Away": { "TeamName": "Uit 1" } } },
      { "Duration": 20, "Interval": 10, "StartUpInterval": 5, "FollowUpInterval": 0, "StartTimeAsString": "19:35", "PublicMatchId": "M3",
        "Field": { "FieldName": "veld 3", "FieldSize": 0.25, "FieldOffsetDescription": "A1" },
        "Teams": { "Home": { "TeamName": "Thuis 35+1" }, "Away": { "TeamName": "Uit 35+1" } } },
      { "StartTimeAsString": "10:00", "Field": { "FieldName": "veld 4", "FieldSize": 1 },
        "Teams": { "Home": { "TeamName": "A" }, "Away": { "TeamName": "B" } } },
      { "StartTimeAsString": "11:00", "Teams": { "Home": { "TeamName": "Zonder" }, "Away": { "TeamName": "Veld" } } }
    ], "UnscheduledMatches": [], "OtherActivities": [] }
    """;

    [Fact]
    public void Parse_NeemtVeldStartEnVolledigeBezettingOverUitSportlink()
    {
        var blokken = SportlinkVeldplannerParser.Parse(Json);

        blokken.Should().HaveCount(4, "een item zonder veld wordt overgeslagen");
        blokken[0].Should().Be(new SportlinkVeldplannerBlok("Thuis O11-1 - Uit O11-1", "veld 2 B", "09:00", 0.5m, 75, "M1", AanvangsTijd: "09:00"));
    }

    [Fact]
    public void Parse_VolVeld_ZonderDeelaanduidingEnMetUitloop()
    {
        var blok = SportlinkVeldplannerParser.Parse(Json)[1];

        blok.Veld.Should().Be("veld 1", "bij een heel veld hoort geen A/B-aanduiding");
        blok.DuurMinuten.Should().Be(110, "90 speelduur + 15 pauze + 5 uitloop");
    }

    [Fact]
    public void Parse_Kwartveld_PauzeIsTienEnInloopVerschuiftDeStart()
    {
        var blok = SportlinkVeldplannerParser.Parse(Json)[2];

        blok.Veld.Should().Be("veld 3 A1");
        blok.Veldafmeting.Should().Be(0.25m);
        blok.StartTijd.Should().Be("19:30", "het inloopdeel hoort bij het blok");
        blok.AanvangsTijd.Should().Be("19:35", "de aftraptijd zelf blijft bewaard voor de koppeling (#2012)");
        blok.DuurMinuten.Should().Be(35, "5 inloop + 20 speelduur + 10 pauze");
    }

    [Fact]
    public void Parse_OntbrekendeDuur_GebruiktSportlinksEigenStandaard()
        => SportlinkVeldplannerParser.Parse(Json)[3].DuurMinuten.Should().Be(SportlinkVeldplannerParser.StandaardDuur);

    [Fact]
    public void Parse_ZonderScheduledMatches_GeeftLegeLijst()
        => SportlinkVeldplannerParser.Parse("{}").Should().BeEmpty();

    [Fact]
    public void Parse_OngeldigeJson_GooitJsonException()
    {
        var act = () => SportlinkVeldplannerParser.Parse("geen json");
        act.Should().Throw<System.Text.Json.JsonException>();
    }

    private static SportlinkVeldplannerBlok Blok(string? publicId, long? externId = null, string label = "Thuis - Uit", string start = "09:00")
        => new(label, "veld 1", start, 1m, 75, publicId, externId);

    private static EigenSleutel Eigen(string? publicId = null, long? nummer = null) => new(publicId, nummer);

    [Fact]
    public void Koppel_OpPublicMatchId_OngeachtDeNaamEnDeStarttijd()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { Eigen("M1") }, new[] { Blok("M1", label: "Heel Andere Naam - Nog Anders", start: "17:00") })
            .Should().ContainKey(0, "de koppeling kijkt nooit naar naam of tijd (#1915)");

    [Fact]
    public void Koppel_ZelfdeNaamMaarAnderPublicMatchId_KoppeltNiet()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { Eigen("M1") }, new[] { Blok("M2", label: "Thuis - Uit") })
            .Should().BeEmpty("een naam is geen identiteit");

    [Fact]
    public void Koppel_ZonderEnigeSleutel_KoppeltNooit()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { Eigen() }, new[] { Blok(null, label: "Thuis - Uit") })
            .Should().BeEmpty();

    [Fact]
    public void Koppel_ElkBlokHooguitEenmaal()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(new[] { Eigen("M1"), Eigen("M1") }, new[] { Blok("M1") });

        res.Should().ContainSingle().Which.Key.Should().Be(0);
    }

    [Fact]
    public void Koppel_RondeTwee_Wedstrijdnummer_AlsPublicMatchIdOntbreekt()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { Eigen(null, 101066) }, new[] { Blok("M9", externId: 101066) })
            .Should().ContainKey(0, "wedstrijdnummer = ExternalMatchId");

    [Fact]
    public void Koppel_RondeTwee_NummerDubbelBijEigenRegels_KoppeltNiet()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { Eigen(null, 1), Eigen(null, 1) }, new[] { Blok("M9", externId: 1) })
            .Should().BeEmpty("een clubwedstrijd heeft vaak nummer 1; dat is niet eenduidig");

    [Fact]
    public void Koppel_RondeTwee_NummerDubbelBijBlokken_KoppeltNiet()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { Eigen(null, 7) }, new[] { Blok("M8", externId: 7), Blok("M9", externId: 7) })
            .Should().BeEmpty();

    [Fact]
    public void Koppel_RondeTwee_NeemtGeenBlokDatRondeEenAlHeeft()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { Eigen(null, 5), Eigen("M1", 5) }, new[] { Blok("M1", externId: 5) });

        res.Should().ContainSingle().Which.Key.Should().Be(1, "het PublicMatchId gaat voor");
    }

    [Fact]
    public void Koppel_OnbekendNummerBijBlok_KoppeltNiet()
        => SportlinkVeldplannerKoppeling.Koppel(new[] { Eigen(null, 5) }, new[] { Blok("M1", externId: null) }).Should().BeEmpty();

    // #2012: een toernooi dat per veld als aparte clubwedstrijd is ingevoerd, draagt op elk veld hetzelfde wedstrijdnummer.
    private static SportlinkVeldplannerBlok BlokOp(string publicId, long nummer, string veld, string start = "12:00")
        => new("toernooi - toernooi", veld, start, 1m, 330, publicId, nummer);

    private static EigenSleutel EigenOp(long nummer, string? veld, string? tijd = "12:00") => new(null, nummer, veld, tijd);

    [Fact]
    public void Koppel_RondeDrie_ZelfdeNummerOpVerschillendeVelden_KoppeltElkAanZijnEigenVeld()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { EigenOp(19, "veld 1"), EigenOp(19, "veld 3") },
            new[] { BlokOp("M3", 19, "veld 3"), BlokOp("M1", 19, "veld 1") });

        res.Should().HaveCount(2, "het nummer is de sleutel, het veld het onderscheid daarbinnen");
        res[0].PublicMatchId.Should().Be("M1");
        res[1].PublicMatchId.Should().Be("M3");
    }

    [Fact]
    public void Koppel_RondeDrie_ZelfdeNummerEnZelfdeVeld_KoppeltOpVeldEnTijd()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { EigenOp(19, "veld 1", "9:30"), EigenOp(19, "veld 1", "14:00") },
            new[] { BlokOp("M-middag", 19, "veld 1", "14:00"), BlokOp("M-ochtend", 19, "veld 1", "09:30") });

        res[0].PublicMatchId.Should().Be("M-ochtend", "\"9:30\" en \"09:30\" zijn dezelfde tijd");
        res[1].PublicMatchId.Should().Be("M-middag");
    }

    [Fact]
    public void Koppel_RondeDrie_VeldGelijkMaarStarttijdVerschoven_KoppeltOpVeld()
    {
        // De tijd in onze kopie loopt achter op Sportlink; het veld is binnen het nummer nog wel eenduidig.
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { EigenOp(19, "veld 1"), EigenOp(19, "Veld 3") },
            new[] { BlokOp("M1", 19, "veld 1", "11:45"), BlokOp("M3", 19, "veld 3", "11:45") });

        res[0].PublicMatchId.Should().Be("M1");
        res[1].PublicMatchId.Should().Be("M3");
    }

    /// <summary>
    /// De hele keten van parser tot koppeling (review #2013): Sportlink trekt het inloopdeel van het blokbegin af, onze
    /// regel kent de aftraptijd. Vergeleken wordt aftrap met aftrap, anders koppelt met inloop geen van beide.
    /// </summary>
    [Fact]
    public void Koppel_RondeDrie_ZelfdeNummerEnVeldMetInloop_KoppeltOpDeAftraptijdVanSportlink()
    {
        const string json = """
            { "ScheduledMatches": [
              { "PublicMatchId": "M-laat", "StartTimeAsString": "11:30", "Duration": 60, "StartUpInterval": 15,
                "Field": { "FieldName": "veld 1", "FieldSize": 1 },
                "Teams": { "Home": { "TeamName": "toernooi" }, "Away": { "TeamName": "toernooi" } } },
              { "PublicMatchId": "M-vroeg", "StartTimeAsString": "09:30", "Duration": 60, "StartUpInterval": 15,
                "Field": { "FieldName": "veld 1", "FieldSize": 1 },
                "Teams": { "Home": { "TeamName": "toernooi" }, "Away": { "TeamName": "toernooi" } } }
            ] }
            """;
        var blokken = SportlinkVeldplannerParser.Parse(json).Select(b => b with { ExternalMatchId = 19 }).ToList();
        blokken.Select(b => (b.StartTijd, b.AanvangsTijd)).Should().BeEquivalentTo(
            new[] { ("11:15", "11:30"), ("09:15", "09:30") }, "het blok begint bij de inloop, de aftrap blijft bewaard");

        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { EigenOp(19, "veld 1", "09:30"), EigenOp(19, "veld 1", "11:30") }, blokken);

        res.Should().HaveCount(2);
        res[0].PublicMatchId.Should().Be("M-vroeg");
        res[1].PublicMatchId.Should().Be("M-laat");
        res[0].StartTijd.Should().Be("09:15", "de weergave houdt het blokbegin van Sportlink");
    }

    /// <summary>Review #2013: zonder leestekens zou "veld 1-2" gelijk zijn aan "veld 12" en verdween een echte afwijking.</summary>
    [Fact]
    public void Koppel_RondeDrie_VeldnaamMetAnderLeesteken_IsEenAnderVeld()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { EigenOp(19, "veld 1-2"), EigenOp(19, "veld 3") }, new[] { BlokOp("M12", 19, "veld 12") })
            .Should().BeEmpty("\"veld 1-2\" is niet \"veld 12\"; het blok hoort bij geen van beide regels");

    [Fact]
    public void Koppel_RondeDrie_EenVerplaatstInSportlink_DeOverblijvendeHorenBijElkaar()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { EigenOp(19, "veld 1"), EigenOp(19, "veld 3") },
            new[] { BlokOp("M-verplaatst", 19, "veld 4"), BlokOp("M3", 19, "veld 3") });

        res[1].PublicMatchId.Should().Be("M3");
        res[0].PublicMatchId.Should().Be("M-verplaatst", "Sportlink is leidend: na het eenduidige veld blijft precies één paar over");
    }

    [Fact]
    public void Koppel_RondeDrie_ZelfdeNummerVeldEnTijd_KoppeltNiet()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { EigenOp(19, "veld 1"), EigenOp(19, "veld 1") },
                new[] { BlokOp("M1", 19, "veld 1"), BlokOp("M2", 19, "veld 1") })
            .Should().BeEmpty("niet vast te stellen welke regel bij welk blok hoort: de afwijking blijft zichtbaar");

    [Fact]
    public void Koppel_RondeDrie_GeenEnkelVeldKomtOvereen_KoppeltNiet()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { EigenOp(19, "veld 1"), EigenOp(19, "veld 2") },
                new[] { BlokOp("M3", 19, "veld 3"), BlokOp("M4", 19, "veld 4") })
            .Should().BeEmpty("zonder overeenkomst is elke keuze een gok");

    [Fact]
    public void Koppel_RondeDrie_TweeEigenRegelsEnEenBlok_KoppeltAlleenDeRegelOpDatVeld()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { EigenOp(19, "veld 1"), EigenOp(19, "veld 3") }, new[] { BlokOp("M3", 19, "veld 3") });

        res.Should().ContainSingle().Which.Key.Should().Be(1, "de regel op veld 1 kent Sportlink niet");
    }

    [Fact]
    public void Koppel_RondeDrie_ZonderVeldBijDeEigenRegels_KoppeltNiet()
        => SportlinkVeldplannerKoppeling.Koppel(
                new[] { EigenOp(19, null, null), EigenOp(19, " ", null) },
                new[] { BlokOp("M1", 19, "veld 1"), BlokOp("M3", 19, "veld 3") })
            .Should().BeEmpty();

    [Fact]
    public void Koppel_RondeDrie_BlijftBinnenHetNummer_EnLaatAndereNummersMetRust()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { EigenOp(19, "veld 1"), EigenOp(19, "veld 3"), EigenOp(20, "veld 2") },
            new[] { BlokOp("M-ander", 21, "veld 2"), BlokOp("M1", 19, "veld 1"), BlokOp("M3", 19, "veld 3") });

        res.Keys.Should().BeEquivalentTo(new[] { 0, 1 }, "een gelijk veld bij een ander nummer is geen koppeling");
    }

    [Fact]
    public void Koppel_RondeDrie_NeemtGeenBlokDatRondeEenAlHeeft()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { new EigenSleutel("M1", 19, "veld 3", "12:00"), EigenOp(19, "veld 1") },
            new[] { BlokOp("M1", 19, "veld 1"), BlokOp("M3", 19, "veld 3") });

        res[0].PublicMatchId.Should().Be("M1", "het PublicMatchId gaat voor, ook als het veld anders zegt");
        res[1].PublicMatchId.Should().Be("M3", "na ronde 1 blijft precies één paar over");
    }

    [Fact]
    public void Koppel_TweeWedstrijdenMetEigenSleutel_KoppelenElkAanHunEigenBlok()
    {
        var res = SportlinkVeldplannerKoppeling.Koppel(
            new[] { Eigen("M2"), Eigen("M1") }, new[] { Blok("M1", start: "09:00"), Blok("M2", start: "13:00") });

        res[0].StartTijd.Should().Be("13:00");
        res[1].StartTijd.Should().Be("09:00");
    }
}
