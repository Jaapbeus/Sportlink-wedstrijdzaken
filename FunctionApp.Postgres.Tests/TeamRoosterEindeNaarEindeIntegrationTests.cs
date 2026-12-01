using AwesomeAssertions;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Planner;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static FunctionApp.Postgres.Tests.TeamRoosterTestData;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// Eén volledige run van <see cref="TeamRoosterOrkestratie.HaalOpAsync"/> met de echte Postgres-poort op geseede
/// ALLSTARS-gegevens (#2032): bezette thuis- en uitdagen, een oefenwedstrijd die de dag vrij laat, een afgelaste
/// wedstrijd zonder nieuwe datum en vrije dagen met een velduitkomst. Vaste datums in 2099, nooit relatief aan vandaag.
/// </summary>
public class TeamRoosterEindeNaarEindeIntegrationTests : IDisposable
{
    private const string Club = "ALLSTARS";
    private const string Team = "ALLSTARS JO13-1";
    private const string Ander = "ALLSTARS JO13-2";
    private static readonly DateOnly Vandaag = new(2099, 1, 5);
    private static readonly DateTimeOffset NuUtc = new(2099, 1, 5, 12, 0, 0, TimeSpan.Zero);
    public void Dispose() => RuimOp(Club);

    [PostgresFact]
    public async Task HaalOp_MetDeEchtePoort_GeeftBezetteVrijeEnAfgelasteDagen()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await VeldAsync(conn, Club, 7731, "Veld 1");
        var id = await TeamAsync(conn, Club, Team);
        await TeamAsync(conn, Club, Ander);
        await WedstrijdAsync(conn, Club, 9830001, Za1, "10:00", Team, "Tegenstander A", thuis: true);
        await WedstrijdAsync(conn, Club, 9830002, Za2, "13:00", Team, "Tegenstander B", thuis: false);
        await WedstrijdAsync(conn, Club, 9830003, Za3, "10:00", Team, "Vriendenclub", thuis: true, soort: "Oefenwedstrijd", competitie: null);
        await WedstrijdAsync(conn, Club, 9830004, Za4, "10:00", Team, "Tegenstander C", thuis: true, status: "Afgelast");
        // Een latere competitiewedstrijd van het team: het programma is dan tussen twee wedstrijden gepubliceerd.
        await WedstrijdAsync(conn, Club, 9830006, new DateOnly(2099, 3, 14), "13:00", Team, "Tegenstander E", thuis: false);
        // Een thuiswedstrijd van een ander team na de eerste vrije dagen: de club kent haar programma dan tot die datum.
        await WedstrijdAsync(conn, Club, 9830005, new DateOnly(2099, 3, 7), "10:00", Ander, "Tegenstander D", thuis: true);
        await ExecAsync(conn, @"
            INSERT INTO public.syncjobs (id, clubcode, status, weekoffsetfrom, weekoffsetto, createdat, startedat, completedat)
            VALUES (@id, @club, 'succeeded', 0, 12, @start, @start, @klaar)",
            ("id", Guid.NewGuid()), ("club", Club), ("start", NuUtc.AddHours(-6)), ("klaar", NuUtc.AddHours(-5)));

        var poort = new PostgresTeamRoosterPoort(ConnectionString, Club, NullLogger.Instance);
        var uitkomst = await TeamRoosterOrkestratie.HaalOpAsync(poort, new TeamRoosterVraag(id, null, 9830001), Vandaag, NuUtc);

        uitkomst.Soort.Should().Be(TeamRoosterUitkomstSoort.Gevonden);
        var rooster = uitkomst.Resultaat!;
        rooster.Seizoen.Should().Be(new SeizoenPeriode(Seizoen, SeizoenVan, SeizoenTot));
        rooster.Spoor.Should().Be("junioren-b");
        rooster.Situatie.Should().Be(Situatie.Verplaatsen);
        rooster.GekozenWedstrijd!.Wedstrijdcode.Should().Be(9830001);
        rooster.DekkingBijgewerktOpUtc.Should().Be(NuUtc.AddHours(-5), "de laatste geslaagde job dekt de datums");
        rooster.AfgelastZonderNieuweDatum.Select(w => w.Wedstrijdcode).Should().Equal(9830004L);
        rooster.VeldNogTeControleren.Should().BeEmpty("alle zeven vrije dagen zijn gecontroleerd");

        Dag(rooster, Za1).Status.Should().Be(DagStatus.Bezet, "thuiswedstrijd in de competitie");
        Dag(rooster, Za2).Status.Should().Be(DagStatus.Bezet, "ook een uitwedstrijd maakt de dag bezet");

        var oefendag = Dag(rooster, Za3);
        oefendag.Status.Should().Be(DagStatus.Vrij, "een oefenwedstrijd telt niet als bezetting");
        oefendag.Oefenwedstrijd.Should().NotBeNull();
        oefendag.Veld.Should().Be(new VeldUitkomst(
            VeldOordeel.Slot, new VeldSlot("Veld 1", new TimeOnly(10, 0), false), MogelijkAlsOefenwedstrijdWijkt: true, Reden: null),
            "het veld van de oefenwedstrijd is vrij voor de nieuwe datum, mits die oefenwedstrijd wijkt");

        Dag(rooster, Za4).Status.Should().Be(DagStatus.Vrij);
        Dag(rooster, Za4).Veld!.Slot.Should().Be(new VeldSlot("Veld 1", new TimeOnly(10, 0), false));
        Dag(rooster, new DateOnly(2099, 3, 7)).Veld!.Slot.Should().Be(
            new VeldSlot("Veld 1", new TimeOnly(11, 15), true), "de thuiswedstrijd van een ander team bezet het veld om 10:00");
        Dag(rooster, new DateOnly(2099, 3, 21)).Status.Should().Be(DagStatus.ProgrammaOnbekend);
    }

    private static RoosterDag Dag(TeamRoosterResultaat rooster, DateOnly datum) => rooster.Dagen.Single(d => d.Datum == datum);
}
