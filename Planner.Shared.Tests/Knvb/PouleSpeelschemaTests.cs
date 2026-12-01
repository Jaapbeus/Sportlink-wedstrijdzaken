using AwesomeAssertions;
using Planner.Shared.Knvb;
using Xunit;

namespace Planner.Shared.Tests.KnvbRegels;

/// <summary>Speelschema uit <c>/poule-indeling</c> (#2045): hoogste speelnummer, alleen 12 of 14 telt. Alleen verzonnen teamnamen.</summary>
public class PouleSpeelschemaTests
{
    /// <summary>Een respons met één object per team; <paramref name="speelnummers"/> als getal of als tekst.</summary>
    private static string Respons(IEnumerable<object> speelnummers)
        => "[" + string.Join(",", speelnummers.Select((n, i) =>
            n is string tekst
                ? $"{{\"teamnaam\":\"Tegenstander {i + 1}\",\"clubrelatiecode\":\"X{i}\",\"eigenteam\":\"NEE\",\"speeldag\":\"zaterdag\",\"speelnummer\":\"{tekst}\",\"starttijd\":\"14:30\"}}"
                : $"{{\"teamnaam\":\"Tegenstander {i + 1}\",\"clubrelatiecode\":\"X{i}\",\"eigenteam\":\"NEE\",\"speeldag\":\"zaterdag\",\"speelnummer\":{n},\"starttijd\":\"14:30\"}}")) + "]";

    [Theory]
    [InlineData(11, 12, 12)]
    [InlineData(12, 12, 12)]
    [InlineData(14, 14, 14)]
    public void Samenvat_PouleVanBekendeGrootte_GeeftHetSchema(int teams, int hoogste, int verwachtSchema)
    {
        // Een poule van 11 teams heeft speelnummers tot 12 (live gemeten); de rest loopt gewoon door.
        var nummers = Enumerable.Range(1, teams - 1).Select(n => (object)n).Append(hoogste);

        var samenvatting = PouleSpeelschema.Samenvat(Respons(nummers));

        samenvatting.Should().NotBeNull();
        samenvatting!.AantalTeams.Should().Be(teams);
        samenvatting.HoogsteSpeelnummer.Should().Be(hoogste);
        samenvatting.Speelschema.Should().Be(verwachtSchema);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(13)]
    [InlineData(16)]
    public void Samenvat_AndereGrootte_GeeftGeenSchema(int hoogste)
    {
        var samenvatting = PouleSpeelschema.Samenvat(Respons(Enumerable.Range(1, hoogste).Select(n => (object)n)));

        samenvatting!.HoogsteSpeelnummer.Should().Be(hoogste);
        samenvatting.Speelschema.Should().BeNull("alleen 12 en 14 hebben een kalenderspoor; nooit raden");
    }

    [Fact]
    public void Samenvat_SpeelnummerAlsTekstEnAlsGetal_GeeftHetzelfde()
    {
        var alsTekst = PouleSpeelschema.Samenvat(Respons(Enumerable.Range(1, 14).Select(n => (object)n.ToString())));
        var alsGetal = PouleSpeelschema.Samenvat(Respons(Enumerable.Range(1, 14).Select(n => (object)n)));

        alsTekst.Should().Be(alsGetal);
        alsTekst!.Speelschema.Should().Be(14);
    }

    [Fact]
    public void Samenvat_GemengdeSpeelnummersEnOnleesbareWaarden_NegeertWatNietLeesbaarIs()
    {
        var json = "[{\"speelnummer\":\"12\"},{\"speelnummer\":\" 7 \"},{\"speelnummer\":\"x\"},{\"speelnummer\":null},{\"teamnaam\":\"Zonder nummer\"},{\"speelnummer\":-3}]";

        var samenvatting = PouleSpeelschema.Samenvat(json);

        samenvatting!.AantalTeams.Should().Be(6);
        samenvatting.HoogsteSpeelnummer.Should().Be(12);
    }

    [Fact]
    public void Samenvat_LegeLijst_IsEenLegePouleZonderSchema()
    {
        var samenvatting = PouleSpeelschema.Samenvat("[]");

        samenvatting.Should().Be(new PouleSamenvatting(0, null));
        samenvatting!.Speelschema.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("niet json")]
    [InlineData("{\"fout\":\"404\"}")]
    [InlineData("\"tekst\"")]
    public void Samenvat_GeenJsonLijst_GeeftNull(string? json)
        => PouleSpeelschema.Samenvat(json).Should().BeNull("een onleesbare respons telt als een mislukte aanroep");

    [Theory]
    [InlineData(12, 12)]
    [InlineData(14, 14)]
    [InlineData(null, null)]
    [InlineData(13, null)]
    [InlineData(0, null)]
    public void NaarSchema_AlleenTwaalfEnVeertien(int? hoogste, int? verwacht)
        => PouleSpeelschema.NaarSchema(hoogste).Should().Be(verwacht);

    [Fact]
    public void KiesPoulecode_EenReguliereRijVanHetTeam_GeeftDiePoule()
    {
        var rijen = new (string?, string?, long?)[]
        {
            ("AllStars 1", "Regulier", 1001), ("AllStars 1", "beker", 2002), ("AllStars 2", "regulier", 3003),
        };

        PouleSpeelschema.KiesPoulecode(rijen, ["allstars 1"]).Should().Be(1001);
    }

    [Fact]
    public void KiesPoulecode_TweeVerschillendeReguliereRijen_KiestNiets()
    {
        var rijen = new (string?, string?, long?)[] { ("AllStars 1", "regulier", 1001), ("AllStars 1", "regulier", 1002) };

        PouleSpeelschema.KiesPoulecode(rijen, ["AllStars 1"]).Should().BeNull();
    }

    [Fact]
    public void KiesPoulecode_DezelfdePouleInTweeSchrijfwijzen_IsEenduidig()
    {
        var rijen = new (string?, string?, long?)[] { ("AllStars 1", "regulier", 1001), (" ALLSTARS S1 ", "regulier", 1001) };

        PouleSpeelschema.KiesPoulecode(rijen, ["AllStars 1", "AllStars S1"]).Should().Be(1001);
    }

    [Fact]
    public void KiesPoulecode_GeenReguliereRijOfGeenPoulecode_GeeftNull()
    {
        var rijen = new (string?, string?, long?)[] { ("AllStars 1", "beker", 2002), ("AllStars 1", "regulier", null), (null, "regulier", 5) };

        PouleSpeelschema.KiesPoulecode(rijen, ["AllStars 1"]).Should().BeNull();
    }
}
