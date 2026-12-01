using System.Collections;
using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Planner.Shared.Teamrooster;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>
/// #2032: contracttest tegen de serverkant (Planner.Endpoints.Teamrooster.TeamRoosterResponse). Het JSON-voorbeeld is
/// met de hand uit de serverklassen geschreven, camelCase zoals de host het uitstuurt, met elk veld gevuld.
/// </summary>
public class TeamroosterContractTests
{
    private const string Wedstrijd = """
        {
          "wedstrijdcode": 123456789012,
          "datum": "2027-03-13",
          "aanvangsTijd": "14:30",
          "thuisUit": "thuis",
          "tegenstander": "ALLSTARS JO11-2",
          "type": "competitie",
          "status": "afgelast",
          "competitie": "Onder 12 (2e fase A-cat)",
          "veld": "Veld 1",
          "accommodatie": "Sportpark Voorbeeld",
          "zelfGepland": true
        }
        """;

    private static readonly string Voorbeeld = $$"""
        {
          "team": "ALLSTARS JO11-1",
          "teamId": 42,
          "seizoen": "2026/2027",
          "seizoenEinde": "2027-06-30",
          "speeldag": "zondag",
          "categorie": "A",
          "categorieIsStandaard": true,
          "categorieBron": "standaard",
          "sportlinkMeldtCategorieA": true,
          "spoor": "junioren-a",
          "regio": "west",
          "kalenderstatus": "gecontroleerd",
          "gekozenWedstrijd": {{Wedstrijd}},
          "kiesbareWedstrijden": [ {{Wedstrijd}} ],
          "situatie": "verplaatsen",
          "fase": 2,
          "reeks": "2e fase",
          "wieBeslist": "clubs",
          "melding": "Let op",
          "snipperdag": {
            "inAanmerking": true, "gebruikt": true, "seizoensGrens": "2027-05-01",
            "aanvraagDeadline": "2027-02-01", "melding": "Deadline 23.59 uur"
          },
          "aanvangstijdAanwijzing": "Kies 10:00",
          "dekkingBijgewerktOp": "2026-12-01T10:15:30+00:00",
          "speeldagen": [
            {
              "datum": "2027-03-20", "doordeweeks": true, "status": "vrij", "statusReden": "Geen wedstrijd",
              "wedstrijden": [ {{Wedstrijd}} ],
              "heeftOefenwedstrijd": true, "fase": 2,
              "veld": {
                "oordeel": "slot", "veldNaam": "Veld 2", "aanvangsTijd": "09:30",
                "afwijkendVanGebruikelijk": true, "mogelijkAlsOefenwedstrijdWijkt": true, "reden": "Vrij"
              },
              "knvb": {
                "oordeel": "past", "wieBeslist": "knvb",
                "akkoordNodig": [ "tegenstander", "knvb", "thuisclub", "melden-bij-knvb" ],
                "uitersteDatum": "2027-04-01", "reden": "Past in de kalender", "isInhaaldag": true
              },
              "voorstelbaar": true, "nietVoorstelbaarReden": "Reden", "rang": 1
            }
          ],
          "afgelastZonderNieuweDatum": [ {{Wedstrijd}} ],
          "gestaakt": [ {{Wedstrijd}} ],
          "veldNogTeControleren": [ "2027-03-20" ]
        }
        """;

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Antwoord_ElkServerveldKomtAanInHetClientmodel()
    {
        var antwoord = JsonSerializer.Deserialize<TeamRoosterResponse>(Voorbeeld, Web)!;

        var leeg = new List<string>();
        Controleer(antwoord, "antwoord", leeg);
        leeg.Should().BeEmpty("elk veld uit het servervoorbeeld moet in het clientmodel aankomen");

        antwoord.CategorieBron.Should().Be("standaard");
        antwoord.DekkingBijgewerktOp.Should().Be(new DateTimeOffset(2026, 12, 1, 10, 15, 30, TimeSpan.Zero));
        antwoord.GekozenWedstrijd!.Wedstrijdcode.Should().Be(123456789012);
        antwoord.Speeldagen.Single().Knvb!.AkkoordNodig.Should().HaveCount(4);
    }

    [Fact]
    public void Kenmerk_ElkServerveldKomtAan()
    {
        const string fase = """
            {"deelnameSleutel":"voorbeeld","versie":2,"pouleCode":20,"competitie":"Onder 13","klasse":"1e klasse",
             "poule":"12","fase":2,"reeks":"najaar","categorie":"B","categorieBron":"sportlink",
             "organiserendDistrict":"District Oost","kalenderRegio":"Oost","regioBron":"sportlink","definitief":true,
             "eersteDuel":"2026-09-12","laatsteDuel":"2026-10-10","wedstrijdcode":100,
             "geldigVanafUtc":"2026-09-01T04:00:00Z","geldigTotUtc":"2026-10-15T04:00:00Z","vervangen":true}
            """;
        var json = $$"""
            { "teamId":7, "teamnaam":"ALLSTARS JO13-1","leeftijdsCategorie":"Onder 13",
              "categorie":"A","snipperdagGebruikt":true,"kalenderRegio":"West","regioKeuze":"handmatig",
              "categorieKeuze":"handmatig","effectieveCategorie":"A","categorieBron":"handmatig",
              "effectieveRegio":"West","regioBron":"handmatig","teControleren":true,
              "actieveIndeling":{{fase}}, "historie":[{{fase}}] }
            """;
        var rij = JsonSerializer.Deserialize<TeamKenmerkDto>(json, Web)!;
        var leeg = new List<string>();
        Controleer(rij, "kenmerk", leeg);
        leeg.Should().BeEmpty();
    }

    [Theory]
    [InlineData("B", false, "handmatig", "B (handmatig)")]
    [InlineData("A", false, "handmatig", "A (handmatig)")]
    [InlineData("B", true, "standaard", "B (standaard)")]
    [InlineData("B", true, null, "B (standaard)")]
    [InlineData("B", false, "sportlink", "B (Sportlink)")]
    [InlineData("A", false, "knvb", "A (KNVB-regel)")]
    public void CategorieTekst_ToontBron(string categorie, bool standaard, string? bron, string verwacht)
    {
        TeamroosterWeergave.CategorieTekst(categorie, standaard, bron).Should().Be(verwacht);
    }

    [Theory]
    [InlineData(true, "standaard", "Sportlink meldt A-cat; stel de categorie in bij Teamkenmerken.")]
    [InlineData(true, null, "Sportlink meldt A-cat; stel de categorie in bij Teamkenmerken.")]
    [InlineData(true, "handmatig", null)]
    [InlineData(false, "standaard", null)]
    public void CategorieHint_AlleenBijSportlinkAcatZonderHandmatigeKeuze(bool meldtA, string? bron, string? verwacht)
    {
        TeamroosterWeergave.CategorieHint(meldtA, bron).Should().Be(verwacht);
    }

    [Fact]
    public void CategorieTekst_ToontBStandaardEnKentGeenUitSportlinkLabelMeer()
    {
        TeamroosterWeergave.CategorieTekst("B", true, "standaard").Should().Be("B (standaard)");
        TeamroosterWeergave.CategorieTekst("B", true, "standaard").Should().NotContain("uit Sportlink");
    }

    /// <summary>Verzamelt paden van waarden die niet zijn gevuld (null, false, 0, lege tekst of lege lijst).</summary>
    private static void Controleer(object? waarde, string pad, List<string> leeg)
    {
        if (waarde is null) { leeg.Add(pad); return; }
        var type = waarde.GetType();
        if (waarde is string s) { if (s.Length == 0) leeg.Add(pad); return; }
        if (waarde is bool b) { if (!b) leeg.Add(pad); return; }
        if (waarde is IEnumerable lijst)
        {
            var i = 0;
            foreach (var item in lijst) Controleer(item, $"{pad}[{i++}]", leeg);
            if (i == 0) leeg.Add(pad);
            return;
        }
        if (type.IsValueType) { if (Equals(waarde, Activator.CreateInstance(type))) leeg.Add(pad); return; }
        foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            Controleer(p.GetValue(waarde), $"{pad}.{p.Name}", leeg);
    }
}
