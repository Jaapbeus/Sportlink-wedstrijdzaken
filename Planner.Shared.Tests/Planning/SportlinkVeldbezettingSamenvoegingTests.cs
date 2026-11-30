using AwesomeAssertions;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Planning;
using Xunit;

namespace Planner.Shared.Tests.Planning;

/// <summary>#1582, #1915: Sportlink is leidend voor de Planning; gekoppeld wordt op sleutel, nooit op naam. Fictieve teamnamen.</summary>
public class SportlinkVeldbezettingSamenvoegingTests
{
    private sealed record Regel(
        string Wedstrijd, string? Tijd, string? Veld, int Duur, string Bron = "Eigen", bool NietInSportlink = false,
        string? PublicMatchId = null, long? Nummer = null, bool NummerDubbel = false, string? DeeplinkId = null);

    private static SportlinkVeldplannerBlok Blok(string label, string start, string veld = "veld 1 A", int duur = 30, string? id = null, long? externId = null)
        => new(label, veld, start, 0.5m, duur, id, externId);

    private static EigenSleutel Sleutel(Regel r) => new(r.PublicMatchId, r.Nummer, r.Veld, r.Tijd);

    private static IReadOnlyList<Regel> Voeg(IReadOnlyList<Regel> eigen, IReadOnlyList<SportlinkVeldplannerBlok>? blokken)
        => SportlinkVeldbezettingSamenvoeging.Voeg(eigen, blokken,
            Sleutel,
            (r, b) => r with { Tijd = b.StartTijd, Veld = b.Veld, Duur = b.DuurMinuten, Bron = "Sportlink" },
            b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten, "Sportlink"),
            r => r with { NietInSportlink = true },
            r => r.Tijd).Regels;

    [Fact]
    public void ZonderSportlink_BlijftDePlanningOngewijzigd()
    {
        var eigen = new[] { new Regel("Thuis 35+1 - Uit 35+1", "19:00", "veld 1", 50) };
        Voeg(eigen, null).Should().BeSameAs(eigen);
    }

    [Fact]
    public void EenGekoppeldeRegel_NeemtVeldTijdEnDuurOverUitSportlink()
    {
        var resultaat = Voeg(new[] { new Regel("Thuis 35+1 - Uit 35+1", "19:00", "veld 1", 50, PublicMatchId: "M1") },
            new[] { Blok("Thuis 35+1 - Uit 35+1", "19:30", "veld 2 B", 40, id: "M1") });

        resultaat.Should().ContainSingle().Which.Should().Be(
            new Regel("Thuis 35+1 - Uit 35+1", "19:30", "veld 2 B", 40, "Sportlink", PublicMatchId: "M1"));
    }

    /// <summary>
    /// De bug van #2012: een toernooi dat per veld als aparte clubwedstrijd is ingevoerd, met op twee velden hetzelfde
    /// wedstrijdnummer. Beide regels stonden er dubbel (niet in Sportlink + alleen in Sportlink), hoe vaak er ook werd
    /// gesynchroniseerd, terwijl veld en tijd aan beide kanten gelijk waren.
    /// </summary>
    [Fact]
    public void TweeClubwedstrijdenMetHetzelfdeWedstrijdnummer_GevenGeenDubbeleRegels()
    {
        var resultaat = SportlinkVeldbezettingSamenvoeging.Voeg(
            new[]
            {
                new Regel("toernooi - toernooi", "12:00", "veld 1", 90, Nummer: 19122026),
                new Regel("Toernooi - Toernooi", "12:00", "veld 2", 90, Nummer: 19121),
                new Regel("toernooi - toernooi", "12:00", "veld 3", 90, Nummer: 19122026),
            },
            new[]
            {
                new SportlinkVeldplannerBlok("toernooi - toernooi", "veld 1", "12:00", 1m, 195, "M1", 19122026),
                new SportlinkVeldplannerBlok("Toernooi - Toernooi", "veld 2", "12:00", 1m, 330, "M2", 19121),
                new SportlinkVeldplannerBlok("toernooi - toernooi", "veld 3", "12:00", 1m, 330, "M3", 19122026),
            },
            Sleutel,
            (r, b) => r with { Tijd = b.StartTijd, Veld = b.Veld, Duur = b.DuurMinuten, Bron = "Sportlink" },
            b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten, "Sportlink"),
            r => r with { NietInSportlink = true },
            r => r.Tijd);

        (resultaat.Gekoppeld, resultaat.NietInSportlink, resultaat.AlleenInSportlink).Should().Be((3, 0, 0));
        resultaat.Regels.Select(r => (r.Veld, r.Duur)).Should().BeEquivalentTo(
            new[] { ("veld 1", 195), ("veld 2", 330), ("veld 3", 330) }, "elke regel neemt de duur over van het blok op zijn eigen veld");
    }

    /// <summary>
    /// #2022: bij een dubbel wedstrijdnummer krijgt de regel de beperking van de Sportlink-knoppen; een regel die aan een blok
    /// gekoppeld is draagt het ID van dat blok, een regel zonder blok niet. Een eenduidige wedstrijd blijft onbeperkt.
    /// </summary>
    [Fact]
    public void DubbelWedstrijdnummer_ZetDeKnoppenbeperkingOpDeEigenRegels()
    {
        var resultaat = SportlinkVeldbezettingSamenvoeging.Voeg(
            new[]
            {
                new Regel("toernooi - toernooi", "12:00", "veld 1", 90, Nummer: 19),
                new Regel("toernooi - toernooi", "12:00", "veld 2", 90, Nummer: 19),
                new Regel("A - B", "10:00", "veld 4", 50, Nummer: 77),
            },
            new[]
            {
                new SportlinkVeldplannerBlok("toernooi - toernooi", "veld 1", "12:00", 1m, 195, "M1", 19, "12:00"),
                new SportlinkVeldplannerBlok("A - B", "veld 4", "10:00", 1m, 60, "M4", 77, "10:00"),
            },
            Sleutel,
            (r, b) => r with { Tijd = b.StartTijd, Veld = b.Veld, Bron = "Sportlink" },
            b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten, "Sportlink"),
            r => r with { NietInSportlink = true },
            r => r.Tijd,
            (r, k) => k.NummerDubbel ? r with { NummerDubbel = true, DeeplinkId = k.DeeplinkPublicMatchId } : r).Regels;

        var gekoppeld = resultaat.Single(r => r.Veld == "veld 1");
        gekoppeld.NummerDubbel.Should().BeTrue();
        gekoppeld.DeeplinkId.Should().Be("M1");
        var onbekend = resultaat.Single(r => r.Veld == "veld 2");
        (onbekend.NummerDubbel, onbekend.DeeplinkId, onbekend.NietInSportlink).Should().Be((true, null, true));
        resultaat.Single(r => r.Veld == "veld 4").NummerDubbel.Should().BeFalse("een eenduidig nummer houdt zijn knoppen");
    }

    /// <summary>
    /// #2022 (review ronde 1): ook als de veldplanner niet te raadplegen is, zijn dubbele nummers uit de eigen regels bekend. Dan
    /// verdwijnen de risicovolle knoppen toch, zonder dat een regel als "niet in Sportlink" wordt gemarkeerd en zonder deeplink.
    /// </summary>
    [Fact]
    public void Terugval_ZonderBlokken_BeperktDubbeleNummersUitDeEigenRegels_ZonderAfwijkingTeMarkeren()
    {
        var resultaat = SportlinkVeldbezettingSamenvoeging.Voeg(
            new[]
            {
                new Regel("toernooi - toernooi", "12:00", "veld 1", 90, Nummer: 19),
                new Regel("toernooi - toernooi", "12:00", "veld 2", 90, Nummer: 19),
                new Regel("A - B", "10:00", "veld 4", 50, Nummer: 77),
                new Regel("toernooi - toernooi", "12:00", "veld 3", 90, PublicMatchId: "M3", Nummer: 19),
            },
            blokken: null,
            Sleutel,
            (r, b) => r,
            b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten, "Sportlink"),
            r => r with { NietInSportlink = true },
            r => r.Tijd,
            (r, k) => k.NummerDubbel ? r with { NummerDubbel = true, DeeplinkId = k.DeeplinkPublicMatchId } : r);

        resultaat.Regels.Select(r => (r.Veld, r.NummerDubbel)).Should().Equal(
            ("veld 1", true), ("veld 2", true), ("veld 4", false), ("veld 3", false));
        resultaat.Regels.Should().OnlyContain(r => !r.NietInSportlink && r.DeeplinkId == null,
            "Sportlink is niet geraadpleegd: geen afwijking en geen blok-ID");
        (resultaat.Gekoppeld, resultaat.NietInSportlink, resultaat.AlleenInSportlink).Should().Be((0, 0, 0));
    }

    [Fact]
    public void Terugval_ZonderBlokken_EnZonderKnoppenDelegate_BlijftDezelfdeInstantie()
    {
        var eigen = new[] { new Regel("A - B", "10:00", "veld 1", 50, Nummer: 5), new Regel("C - D", "10:00", "veld 2", 50, Nummer: 5) };

        Voeg(eigen, null).Should().BeSameAs(eigen);
    }

    [Fact]
    public void ZonderKnoppenDelegate_BlijvenDeRegelsOnbeperkt()
        => Voeg(new[] { new Regel("A - B", "10:00", "veld 1", 50, Nummer: 5), new Regel("C - D", "10:00", "veld 2", 50, Nummer: 5) },
                new[] { new SportlinkVeldplannerBlok("A - B", "veld 1", "10:00", 1m, 50, "M1", 5, "10:00") })
            .Should().OnlyContain(r => !r.NummerDubbel);

    /// <summary>De bug van #1915: de dataservice noemt een club anders dan de veldplanner; dat gaf twee regels voor één wedstrijd.</summary>
    [Fact]
    public void EenAndereClubnaamInDeVeldplanner_GeeftGeenDubbeleRegel()
    {
        var resultaat = SportlinkVeldbezettingSamenvoeging.Voeg(
            new[] { new Regel("Eigen O12-1 - Voorbeeld HSV De O12-1", "10:00", "veld 1", 50, PublicMatchId: "M7") },
            new[] { Blok("Eigen O12-1 - Voorbeeld O12-1", "10:00", id: "M7") },
            Sleutel,
            (r, b) => r with { Bron = "Sportlink" },
            b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten, "Sportlink"),
            r => r with { NietInSportlink = true },
            r => r.Tijd);

        resultaat.Regels.Should().ContainSingle();
        (resultaat.Gekoppeld, resultaat.NietInSportlink, resultaat.AlleenInSportlink).Should().Be((1, 0, 0));
    }

    [Fact]
    public void ZelfdeNaamMaarAnderId_IsGeenKoppeling_BeideBlijvenZichtbaar()
    {
        var resultaat = SportlinkVeldbezettingSamenvoeging.Voeg(
            new[] { new Regel("A - B", "10:00", "veld 1", 50, PublicMatchId: "M1") },
            new[] { Blok("A - B", "10:00", id: "M2") },
            Sleutel, (r, b) => r, b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten, "Sportlink"),
            r => r with { NietInSportlink = true }, r => r.Tijd);

        (resultaat.Gekoppeld, resultaat.NietInSportlink, resultaat.AlleenInSportlink).Should().Be((0, 1, 1));
    }

    [Fact]
    public void EenSportlinkBlokZonderEigenRegel_WordtZelfEenRegel()
    {
        var resultaat = Voeg(new[] { new Regel("Thuis 35+1 - Uit 35+1", "19:30", "veld 1 A", 30, PublicMatchId: "M1") },
            new[] { Blok("Thuis 35+1 - Uit 35+1", "19:30", id: "M1"), Blok("Ander 35+1 - Elders 35+2", "20:30", "veld 1 B", id: "M2") });

        resultaat.Select(r => (r.Wedstrijd, r.Tijd, r.Bron)).Should().Equal(
            ("Thuis 35+1 - Uit 35+1", "19:30", "Sportlink"), ("Ander 35+1 - Elders 35+2", "20:30", "Sportlink"));
    }

    [Fact]
    public void ZonderEigenRegels_ToontDePlanningToch_AlleSportlinkBlokken()
        => Voeg(Array.Empty<Regel>(), new[] { Blok("A - B", "10:00", id: "M1"), Blok("C - D", "10:30", id: "M2") }).Should().HaveCount(2);

    [Fact]
    public void EenEigenRegelDieSportlinkNietKent_BlijftStaan_MetEenZichtbareMarkering()
    {
        var resultaat = Voeg(new[] { new Regel("Verdwenen 35+1 - Weg 35+1", "21:00", "veld 1", 50, PublicMatchId: "M9") },
            new[] { Blok("A - B", "20:00", id: "M1") });

        resultaat.Should().Contain(r => r.Wedstrijd == "Verdwenen 35+1 - Weg 35+1" && r.NietInSportlink);
        resultaat.Should().Contain(r => r.Wedstrijd == "A - B" && !r.NietInSportlink);
    }

    [Fact]
    public void SportlinkAntwoordtMetNulBlokken_DanIsElkeEigenRegelEenAfwijking()
        => Voeg(new[] { new Regel("A - B", "10:00", "veld 1", 50) }, Array.Empty<SportlinkVeldplannerBlok>())
            .Should().ContainSingle().Which.NietInSportlink.Should().BeTrue();

    [Fact]
    public void TweeBlokkenMetDezelfdeGegevens_ZijnTweeWedstrijden()
        => Voeg(Array.Empty<Regel>(), new[] { Blok("A - B", "10:00", id: "M1"), Blok("A - B", "10:00", id: "M2") }).Should().HaveCount(2);

    [Fact]
    public void Resultaat_IsGesorteerdOpTijd_ZonderTijdAchteraan()
    {
        var resultaat = Voeg(new[] { new Regel("Zonder - Tijd", null, null, 0), new Regel("Laat - Laat", "21:00", "veld 1", 30) },
            new[] { Blok("Vroeg - Vroeg", "09:00", id: "M1") });

        resultaat.Select(r => r.Wedstrijd).Should().Equal("Vroeg - Vroeg", "Laat - Laat", "Zonder - Tijd");
    }

    [Theory]
    [InlineData("Tegen 35+3 - Eigen 35+2", "Eigen 35+2", "Tegen 35+3")]          // eigen team is uit: de tegenstander is de thuisploeg
    [InlineData("Eigen 35+2 - Gast 35+1", "Eigen 35+2", "Gast 35+1")]      // eigen team is thuis
    [InlineData("Thuis 35+1 - v.v. Eigen 35+1", "Eigen 35+1", "Thuis 35+1")] // extra clubvoorvoegsel bij precies één kant
    public void Tegenstander_IsDeAndereKantVanHetLabel(string wedstrijd, string team, string verwacht)
        => SportlinkVeldbezettingSamenvoeging.Tegenstander(wedstrijd, team, uitteam: "Eigen 35+2").Should().Be(verwacht);

    [Fact]
    public void Tegenstander_BijUitwedstrijd_IsNietMeerDeEigenPloeg()
    {
        // Voorheen: kolom Tegenstander = uitteam = de eigen ploeg.
        SportlinkVeldbezettingSamenvoeging.Tegenstander("Thuis 35+2 - Eigen 35+1", "Eigen 35+1", uitteam: "Eigen 35+1")
            .Should().Be("Thuis 35+2");
    }

    [Theory]
    [InlineData("Onbekend - Anders", "Eigen 35+1")]   // geen van beide kanten is het eigen team: terugval op de uitploeg
    [InlineData("Alleen een naam", "Eigen 35+1")]     // geen scheidingsteken
    public void Tegenstander_ZonderEenduidigeKant_ValtTerugOpUitteam(string wedstrijd, string team)
        => SportlinkVeldbezettingSamenvoeging.Tegenstander(wedstrijd, team, "Uitteam").Should().Be("Uitteam");

    [Fact]
    public void Tegenstander_ZonderLabelOfTeam_ValtTerugOpUitteam()
    {
        SportlinkVeldbezettingSamenvoeging.Tegenstander(null, "Eigen 35+1", "X").Should().Be("X");
        SportlinkVeldbezettingSamenvoeging.Tegenstander("A - B", null, "X").Should().Be("X");
    }

    [Fact]
    public void SplitsWedstrijd_ZonderScheidingsteken_GeeftGeenUitploeg()
        => SportlinkVeldbezettingSamenvoeging.SplitsWedstrijd("Alleen").Should().Be(("Alleen", (string?)null));

    /// <summary>#1774: de aantallen per uitkomst, zodat de koppelingskwaliteit meetbaar wordt in het log.</summary>
    [Fact]
    public void Voeg_TeltGekoppeldNietInSportlinkEnAlleenInSportlink()
    {
        var eigen = new[]
        {
            new Regel("Thuis 35+1 - Uit 35+1", "19:00", "veld 1", 50, PublicMatchId: "M1"),
            new Regel("Thuis JO11-1 - Uit JO11-1", "09:00", "veld 2", 40, PublicMatchId: "M5")
        };
        var blokken = new[] { Blok("Thuis 35+1 - Uit 35+1", "19:30", id: "M1"), Blok("Ander 1 - Park 1", "11:00", id: "M2") };

        var resultaat = SportlinkVeldbezettingSamenvoeging.Voeg(eigen, blokken,
            Sleutel,
            (r, b) => r with { Bron = "Sportlink" },
            b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten, "Sportlink"),
            r => r with { NietInSportlink = true },
            r => r.Tijd);

        resultaat.Gekoppeld.Should().Be(1);
        resultaat.NietInSportlink.Should().Be(1);
        resultaat.AlleenInSportlink.Should().Be(1);
        resultaat.Regels.Should().HaveCount(3);
    }

    [Fact]
    public void Voeg_ZonderBlokken_AlleAantallenNul_EnDezelfdeRegels()
    {
        var eigen = new[] { new Regel("Thuis 1 - Uit 1", "14:30", "veld 1", 105) };
        var resultaat = SportlinkVeldbezettingSamenvoeging.Voeg<Regel>(eigen, null, Sleutel, (r, _) => r, b => new Regel(b.Label, b.StartTijd, b.Veld, b.DuurMinuten), r => r, r => r.Tijd);
        resultaat.Regels.Should().BeSameAs(eigen);
        (resultaat.Gekoppeld + resultaat.NietInSportlink + resultaat.AlleenInSportlink).Should().Be(0);
    }
}
