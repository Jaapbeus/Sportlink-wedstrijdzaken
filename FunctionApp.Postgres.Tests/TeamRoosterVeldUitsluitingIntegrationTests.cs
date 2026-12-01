using System.Text.Json;
using AwesomeAssertions;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Planner;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using Planner.Shared.Teamrooster;
using Xunit;
using static FunctionApp.Postgres.Tests.TeamRoosterTestData;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// De optionele uitsluiting van de eigen oefenwedstrijd in de bestaande beschikbaarheidscheck (#2032, AC-11 en AC-12):
/// de oefenwedstrijd valt weg uit de teamconflictcontrole én uit de veldbezetting, een tweede boeking op hetzelfde veld
/// blijft meetellen, en zonder uitsluiting is het antwoord ongewijzigd. Eén veld, vaste datum in 2099.
/// </summary>
public class TeamRoosterVeldUitsluitingIntegrationTests : IDisposable
{
    private const string Club = "tc-roosterveld";
    private const string Team = "tc-roosterveld JO13-1";
    private const string Ander = "tc-roosterveld JO13-2";
    private const int VeldNummer = 7721;
    private const string VeldNaam = "Veld 1";

    public void Dispose() => RuimOp(Club);

    private static CheckAvailabilityRequest Verzoek(string tijd = "10:00") => new()
    {
        Datum = Za1.ToString("yyyy-MM-dd"), AanvangsTijd = tijd, LeeftijdsCategorie = "JO13", TeamNaam = Team,
    };

    private static Task<CheckAvailabilityResponse> Controleer(RoosterWedstrijd? uitTeSluiten, string tijd = "10:00")
        => AvailabilityService.CheckAvailabilityAsync(ConnectionString, Verzoek(tijd), NullLogger.Instance, Club, uitTeSluiten);

    private static RoosterWedstrijd Oefen(long? code, string? omschrijving = null) => new(
        code, Za1, new TimeOnly(10, 0), ThuisUit.Thuis, "Vriendenclub", WedstrijdSoort.Oefenwedstrijd, WedstrijdStatus.Gepland,
        null, null, null, VeldNaam, null, omschrijving, code is null);

    private static async Task<NpgsqlConnection> OpstellingAsync()
    {
        var conn = await OpenSchoonAsync(Club);
        await VeldAsync(conn, Club, VeldNummer, VeldNaam);
        await TeamAsync(conn, Club, Team);
        await TeamAsync(conn, Club, Ander);
        return conn;
    }

    private static Task SportlinkOefenAsync(NpgsqlConnection conn, long code, string eigenTeam = Team)
        => WedstrijdAsync(conn, Club, code, Za1, "10:00", eigenTeam, "Vriendenclub", thuis: true, soort: "Oefenwedstrijd", competitie: null);

    [PostgresFact]
    public async Task ZonderUitsluiting_BlijftDeOefenwedstrijdEenTeamconflict()
    {
        await using var conn = await OpstellingAsync();
        await SportlinkOefenAsync(conn, 9820001);

        var antwoord = await Controleer(null);

        antwoord.Beschikbaar.Should().BeFalse();
        antwoord.TeamConflict.Should().NotBeNull();
        antwoord.TeamConflict!.AanvangsTijd.Should().Be("10:00");
    }

    [PostgresFact]
    public async Task MetUitsluiting_TeltDeOefenwedstrijdMetWedstrijdcodeNietMeeVoorTeamEnVeld()
    {
        await using var conn = await OpstellingAsync();
        await SportlinkOefenAsync(conn, 9820001);

        var antwoord = await Controleer(Oefen(9820001));

        antwoord.TeamConflict.Should().BeNull("de oefenwedstrijd zelf is geen conflict");
        antwoord.Beschikbaar.Should().BeTrue(antwoord.Reden);
        antwoord.Toewijzing!.AanvangsTijd.Should().Be("10:00", "het veld dat de oefenwedstrijd bezet, is vrij voor de nieuwe wedstrijd");
        antwoord.Toewijzing.VeldNaam.Should().Be(VeldNaam);
    }

    [PostgresFact]
    public async Task MetUitsluiting_BlijftEenTweedeBoekingOpHetzelfdeVeldMeetellen()
    {
        await using var conn = await OpstellingAsync();
        await SportlinkOefenAsync(conn, 9820001);
        await WedstrijdAsync(conn, Club, 9820002, Za1, "10:00", Ander, "Tegenstander", thuis: true);

        var antwoord = await Controleer(Oefen(9820001));

        antwoord.TeamConflict.Should().BeNull();
        antwoord.Beschikbaar.Should().BeFalse("het enige veld is door een andere wedstrijd bezet");
        antwoord.Reden.Should().Contain("10:00");
    }

    [PostgresFact]
    public async Task MetUitsluiting_SluitAlleenDeOpgegevenWedstrijdcodeUit()
    {
        await using var conn = await OpstellingAsync();
        await SportlinkOefenAsync(conn, 9820001);

        var antwoord = await Controleer(Oefen(9829999));

        antwoord.TeamConflict.Should().NotBeNull("een andere code sluit deze oefenwedstrijd niet uit");
    }

    [PostgresFact]
    public async Task MetUitsluiting_TeltEenZelfGeplandeOefenwedstrijdZonderCodeNietMee()
    {
        await using var conn = await OpstellingAsync();
        await PlanOefenAsync(conn, Team);
        var uit = Oefen(null, $"{Team} - Vriendenclub");

        (await Controleer(null)).TeamConflict.Should().NotBeNull("zonder uitsluiting is de zelf geplande oefenwedstrijd een conflict");
        var antwoord = await Controleer(uit);

        antwoord.TeamConflict.Should().BeNull();
        antwoord.Beschikbaar.Should().BeTrue(antwoord.Reden);
        antwoord.Toewijzing!.AanvangsTijd.Should().Be("10:00");
    }

    [PostgresFact]
    public async Task MetUitsluiting_BlijftEenAndereBoekingOpHetVeldVanEenZelfGeplandeOefenwedstrijdMeetellen()
    {
        await using var conn = await OpstellingAsync();
        await PlanOefenAsync(conn, Team);
        await WedstrijdAsync(conn, Club, 9820003, Za1, "10:00", Ander, "Tegenstander", thuis: true);

        var antwoord = await Controleer(Oefen(null, $"{Team} - Vriendenclub"));

        antwoord.TeamConflict.Should().BeNull();
        antwoord.Beschikbaar.Should().BeFalse("de wedstrijd van het andere team op hetzelfde veld en tijdstip blijft staan");
    }

    [PostgresFact]
    public async Task ZonderUitsluiting_IsHetAntwoordOngewijzigd()
    {
        await using var conn = await OpstellingAsync();

        var publiek = () => AvailabilityService.CheckAvailabilityAsync(ConnectionString, Verzoek(), NullLogger.Instance, Club);

        // Vrije dag, teamconflict en een bezet veld: het publieke pad en de overload zonder uitsluiting geven hetzelfde antwoord.
        await GelijkAanAsync(publiek, () => Controleer(null));
        await SportlinkOefenAsync(conn, 9820001);
        await GelijkAanAsync(publiek, () => Controleer(null));
        await WedstrijdAsync(conn, Club, 9820002, Za1, "10:00", Ander, "Tegenstander", thuis: true);
        await GelijkAanAsync(publiek, () => Controleer(null));
        await GelijkAanAsync(publiek, () => Controleer(Oefen(null, null)), "een uitsluiting zonder code en zonder naam sluit niets uit");
    }

    [PostgresFact]
    public async Task Poort_GeeftDeUitsluitingDoorAanDeBestaandeCheck()
    {
        await using var conn = await OpstellingAsync();
        await SportlinkOefenAsync(conn, 9820001);
        var poort = new PostgresTeamRoosterPoort(ConnectionString, Club, NullLogger.Instance);
        VeldControleVraag Vraag(RoosterWedstrijd? uit) => new(Za1, Team, "JO13", new TimeOnly(10, 0), null, uit);

        var zonder = await poort.ControleerVeldAsync(Vraag(null));
        var met = await poort.ControleerVeldAsync(Vraag(Oefen(9820001)));

        zonder.Beschikbaar.Should().BeFalse();
        zonder.HeeftTeamConflict.Should().BeTrue();
        met.Beschikbaar.Should().BeTrue();
        met.HeeftTeamConflict.Should().BeFalse();
    }

    private static Task PlanOefenAsync(NpgsqlConnection conn, string team) => ExecAsync(conn, @"
        INSERT INTO planner.geplandewedstrijden (datum, aanvangstijd, eindtijd, veldnummer, leeftijdscategorie, teamnaam, tegenstander, status, clubcode)
        VALUES (@datum, '10:00', '11:00', @veld, 'JO13', @team, 'Vriendenclub', 'Bevestigd', @club)",
        ("datum", Za1), ("veld", VeldNummer), ("team", team), ("club", Club));

    private static async Task GelijkAanAsync(
        Func<Task<CheckAvailabilityResponse>> verwacht, Func<Task<CheckAvailabilityResponse>> werkelijk, string? reden = null)
        => JsonSerializer.Serialize(await werkelijk()).Should().Be(JsonSerializer.Serialize(await verwacht()), reden);
}
