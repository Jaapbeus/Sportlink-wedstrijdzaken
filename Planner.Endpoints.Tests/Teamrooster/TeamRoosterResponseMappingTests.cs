using System.Text.Json;
using AwesomeAssertions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>De JSON-vorm van het teamrooster (#2032) moet overeenkomen met wat de Blazor-client verwacht.</summary>
public class TeamRoosterResponseMappingTests
{
    private static readonly DateOnly Jan23 = D("2027-01-23");

    private static async Task<TeamRoosterResponse> Volledig()
    {
        var poort = new FakeTeamRoosterPoort { Wedstrijden = Programma(), SnipperdagGebruikt = true };
        poort.Wedstrijden.Add(Wedstrijd(Jan23, 200, WedstrijdSoort.Oefenwedstrijd));
        poort.Wedstrijden.Add(Wedstrijd(D("2027-02-06"), 201, status: WedstrijdStatus.Afgelast));
        poort.Wedstrijden.Add(Wedstrijd(D("2027-02-13"), 202, status: WedstrijdStatus.Gestaakt));
        poort.Veld = _ => FakeAntwoord.LaterSlot("12:30");
        var u = await TeamRoosterOrkestratie.HaalOpAsync(poort, Vraag(vanaf: Jan23, aantal: 1), Vandaag, Nu);
        return TeamRoosterResponseMapping.Van(u.Resultaat!);
    }

    [Fact]
    public async Task VolledigResultaat_KoppenEnLijsten()
    {
        var r = await Volledig();

        r.Team.Should().Be("ALLSTARS 1");
        r.TeamId.Should().Be(7);
        r.Seizoen.Should().Be("2026/2027");
        r.SeizoenEinde.Should().Be("2027-06-30");
        r.Speeldag.Should().Be("zaterdag");
        r.Categorie.Should().Be("B");
        r.CategorieIsStandaard.Should().BeTrue();
        r.CategorieBron.Should().Be("standaard");
        r.Spoor.Should().Be("senioren-b");
        r.Regio.Should().Be("West");
        r.Kalenderstatus.Should().Be("gecontroleerd");
        r.Situatie.Should().Be("verplaatsen");
        r.WieBeslist.Should().Be("clubs");
        r.Fase.Should().BeNull();
        r.DekkingBijgewerktOp.Should().Be(Nu.AddHours(-2));
        r.Snipperdag.Should().NotBeNull();
        r.Snipperdag!.Gebruikt.Should().BeTrue();
        r.GekozenWedstrijd!.Wedstrijdcode.Should().Be(100);
        r.GekozenWedstrijd.Datum.Should().Be("2026-12-05");
        r.GekozenWedstrijd.AanvangsTijd.Should().Be("10:00");
        r.GekozenWedstrijd.ThuisUit.Should().Be("thuis");
        r.GekozenWedstrijd.Type.Should().Be("competitie");
        r.GekozenWedstrijd.Status.Should().Be("gepland");
        r.AfgelastZonderNieuweDatum.Should().ContainSingle().Which.Status.Should().Be("afgelast");
        r.Gestaakt.Should().ContainSingle().Which.Status.Should().Be("gestaakt");
        r.VeldNogTeControleren.Should().NotBeEmpty().And.OnlyContain(d => d.Length == 10);
    }

    [Fact]
    public async Task VolledigResultaat_Dagen()
    {
        var r = await Volledig();

        var bezet = r.Speeldagen.Single(d => d.Datum == "2026-12-12");
        bezet.Status.Should().Be("bezet");
        bezet.Veld.Should().BeNull();
        bezet.Wedstrijden.Should().ContainSingle();

        var uit = r.Speeldagen.Single(d => d.Datum == "2027-01-16");
        uit.Wedstrijden.Single().ThuisUit.Should().Be("uit");

        var vrij = r.Speeldagen.Single(d => d.Datum == "2027-01-23");
        vrij.Status.Should().Be("vrij");
        vrij.HeeftOefenwedstrijd.Should().BeTrue();
        vrij.Voorstelbaar.Should().BeTrue();
        vrij.Rang.Should().Be(1);
        vrij.Veld!.Oordeel.Should().Be("slot");
        vrij.Veld.AanvangsTijd.Should().Be("12:30");
        vrij.Veld.VeldNaam.Should().Be("Veld 2");
        vrij.Veld.AfwijkendVanGebruikelijk.Should().BeTrue();
        vrij.Veld.MogelijkAlsOefenwedstrijdWijkt.Should().BeTrue();
        vrij.Knvb!.Oordeel.Should().Be("past");
        vrij.Knvb.WieBeslist.Should().Be("clubs");
        vrij.Knvb.AkkoordNodig.Should().Contain("tegenstander");
        vrij.Knvb.UitersteDatum.Should().Be("2027-01-30");

        r.Speeldagen.Single(d => d.Datum == "2026-12-19").Knvb!.Oordeel.Should().Be("onbekend");
    }

    [Fact]
    public async Task SerialiseertInCamelCaseMetTekstwaardenEnZonderEnumGetallen()
    {
        var r = await Volledig();

        var json = JsonSerializer.Serialize(r, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var doc = JsonDocument.Parse(json);
        var wortel = doc.RootElement;

        foreach (var naam in new[]
                 {
                     "team", "teamId", "seizoen", "seizoenEinde", "speeldag", "categorie", "categorieIsStandaard", "categorieBron",
                     "spoor", "regio", "kalenderstatus", "gekozenWedstrijd", "situatie", "fase", "reeks", "wieBeslist", "melding",
                     "snipperdag", "aanvangstijdAanwijzing", "dekkingBijgewerktOp", "speeldagen", "afgelastZonderNieuweDatum",
                     "gestaakt", "veldNogTeControleren",
                 })
            wortel.TryGetProperty(naam, out _).Should().BeTrue($"'{naam}' hoort in het antwoord");

        wortel.GetProperty("dekkingBijgewerktOp").GetString().Should().EndWith("+00:00").And.StartWith("2026-11-30T10:00:00");
        wortel.GetProperty("speeldagen")[0].GetProperty("status").ValueKind.Should().Be(JsonValueKind.String);
        wortel.GetProperty("gekozenWedstrijd").GetProperty("aanvangsTijd").GetString().Should().Be("10:00");
    }

    [Fact]
    public async Task ZonderGekozenWedstrijd_OptioneleKoppenZijnNull()
    {
        var poort = new FakeTeamRoosterPoort { Wedstrijden = Programma() };
        var u = await TeamRoosterOrkestratie.HaalOpAsync(poort, Vraag(code: null), Vandaag, Nu);

        var r = TeamRoosterResponseMapping.Van(u.Resultaat!);

        r.GekozenWedstrijd.Should().BeNull();
        r.Situatie.Should().BeNull();
        r.WieBeslist.Should().BeNull();
        r.Snipperdag.Should().BeNull();
        r.Speeldagen.Should().OnlyContain(d => d.Veld == null && d.Knvb == null);
    }

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("", true, null)]
    [InlineData("  ", true, null)]
    [InlineData("A", true, "A")]
    [InlineData("B", true, "B")]
    [InlineData(" A ", true, "A")]
    [InlineData("C", false, null)]
    [InlineData("a", false, null)]
    [InlineData("AB", false, null)]
    public void CategorieValidatie(string? invoer, bool geldig, string? verwacht)
    {
        var ok = TeamKenmerkValidatie.TryNormaliseerCategorie(invoer, out var categorie, out var fout);

        ok.Should().Be(geldig);
        categorie.Should().Be(verwacht);
        if (geldig) fout.Should().BeNull();
        else fout.Should().Contain("Ongeldige categorie");
    }

    [Fact]
    public void KenmerkDtoHeeftDeVerwachteJsonNamen()
    {
        var json = JsonSerializer.Serialize(
            new TeamKenmerkDto { TeamId = 7, Teamnaam = "ALLSTARS 1", LeeftijdsCategorie = "Senioren", Categorie = null, SnipperdagGebruikt = true },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        using var bericht = JsonDocument.Parse(json);
        var rij = bericht.RootElement;
        rij.GetProperty("teamId").GetInt32().Should().Be(7);
        rij.GetProperty("categorie").ValueKind.Should().Be(JsonValueKind.Null);
        rij.GetProperty("snipperdagGebruikt").GetBoolean().Should().BeTrue();
        rij.GetProperty("actieveIndeling").ValueKind.Should().Be(JsonValueKind.Null);
        rij.GetProperty("historie").GetArrayLength().Should().Be(0);
        rij.GetProperty("regioKeuze").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
