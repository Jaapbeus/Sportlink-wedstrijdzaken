using AwesomeAssertions;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Email;
using FunctionApp.Postgres.Processing;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using Npgsql;
using Planner.Shared.Email;
using Planner.Shared.TeamResolution;
using Xunit;
using static FunctionApp.Postgres.Tests.TeamRoosterTestData;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// AC-26 (#2032) van binnenkomend bericht tot gegenereerd antwoord op de Postgres-tier: <see cref="BerichtPipeline.VerwerkMetPlannerAsync"/>
/// en <see cref="BerichtPipeline.BouwTemplateAntwoord"/> samen, met het echte teamrooster. De klok van het herplanpad staat vast
/// op 30 november 2026 en het seizoen is 2026/2027 (het enige seizoen met KNVB-regels), met een eigen, gecontroleerde kalender
/// voor een eigen regio. Een afgelaste thuiswedstrijd krijgt voorstellen met veld, een uitwedstrijd datums zonder veld en twee
/// wedstrijden op één dag leiden tot een vraag om verduidelijking.
/// </summary>
public class BerichtPipelineTeamroosterIntegrationTests : IAsyncLifetime
{
    private const string Club = "ALLSTARS";
    private const string Team = "ALLSTARS JO13-1";
    private const string Ander = "ALLSTARS JO13-2";
    private const string Regio = "Ztest2032";
    private static readonly DateTimeOffset Nu = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private NpgsqlConnection _conn = null!;
    private Func<DateTimeOffset> _oudeKlok = null!;

    public async Task InitializeAsync()
    {
        _oudeKlok = BerichtPipeline.HerplanKlok;
        BerichtPipeline.HerplanKlok = () => Nu;
        _conn = await OpenSchoonAsync(Club, regio: Regio);
        await ExecAsync(_conn, "DELETE FROM public.clubseason WHERE clubcode = @club", ("club", Club));
        await ExecAsync(_conn, "INSERT INTO public.clubseason (clubcode, name, datefrom, dateuntil) VALUES (@club, '2026-2027', '2026-07-01', '2027-06-30')", ("club", Club));
        await VeldAsync(_conn, Club, 7731, "Veld 1");
        await TeamAsync(_conn, Club, Team);
        await TeamAsync(_conn, Club, Ander);
        await ExecAsync(_conn, @"
            INSERT INTO public.syncjobs (id, clubcode, status, weekoffsetfrom, weekoffsetto, createdat, startedat, completedat)
            VALUES (@id, @club, 'succeeded', 0, 12, @start, @start, @klaar)",
            ("id", Guid.NewGuid()), ("club", Club), ("start", Nu.AddHours(-6)), ("klaar", Nu.AddHours(-5)));
        await KalenderAsync();
        // Een latere competitiewedstrijd (programma gepubliceerd) en een thuiswedstrijd van een ander team (programma van de club bekend).
        await WedstrijdAsync(_conn, Club, 9840010, new DateOnly(2027, 3, 13), "13:00", Team, "Tegenstander Z", thuis: false, competitie: "Onder 13");
        await WedstrijdAsync(_conn, Club, 9840011, new DateOnly(2027, 3, 6), "10:00", Ander, "Tegenstander Y", thuis: true, competitie: "Onder 13");
    }

    public Task DisposeAsync()
    {
        BerichtPipeline.HerplanKlok = _oudeKlok;
        _conn.Dispose();
        RuimOp(Club);
        using var conn = new NpgsqlConnection(ConnectionString);
        conn.Open();
        using var cmd = new NpgsqlCommand(
            "DELETE FROM public.knvbkalenderspoordag WHERE regio = @r; DELETE FROM public.knvbkalenderversie WHERE regio = @r", conn);
        cmd.Parameters.AddWithValue("r", Regio);
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private async Task KalenderAsync()
    {
        foreach (var spoor in new[] { "junioren-a", "junioren-b" })
        {
            await ExecAsync(_conn, @"
                INSERT INTO public.knvbkalenderversie (seizoen, regio, spoor, status, startdatum, bronversie, gecontroleerdop)
                VALUES ('2026/2027', @r, @s, 'gecontroleerd', '2026-09-19', 'test', '2026-11-01');
                INSERT INTO public.knvbkalenderspoordag (seizoen, regio, spoor, datum, dagtype, fase)
                SELECT '2026/2027', @r, @s, d::date,
                       CASE WHEN d::date BETWEEN '2026-12-19' AND '2027-01-09' THEN 'Vrij'
                            WHEN d::date >= '2027-02-27' THEN 'Inhaal' ELSE 'Competitie' END, NULL
                FROM generate_series('2026-09-19'::date, '2027-03-06'::date, interval '7 days') AS d",
                ("r", Regio), ("s", spoor));
        }
    }

    private static BerichtClassificatie Bericht(string datum) => new()
    {
        Type = VerzoekType.HerplanVerzoek, TeamNaam = Team, Datum = datum, NamensWie = NamensWie.Tegenstander,
    };

    private static InkomendBericht Mail() => new()
    {
        MessageId = "msg-roos", Afzender = "tegenstander@allstars-fc.test", AfzenderNaam = "Jan de Vries",
        Onderwerp = "Verzoek tot verzetten", OntvangstDatum = DateTime.UtcNow,
    };

    private static readonly ClubAppSettingsSnapshot Instellingen = new(
        PlannerAfzenderNaam: "Testclub", CoordinatorNaam: null, CoordinatorFunctie: null, EmailVoetnoot: null,
        HerplanDeadlineDagen: 8, KnvbPdfBijlageIngeschakeld: false, KnvbStandaardRegio: Regio);

    private static async Task<(JObject Json, string Body)> VerwerkAsync(BerichtClassificatie classificatie)
    {
        var bericht = Mail();
        var json = await BerichtPipeline.VerwerkMetPlannerAsync(
            classificatie, bericht, NullLogger.Instance, new FakeTeamResolver(), Club, Instellingen);
        var (_, body) = await BerichtPipeline.BouwTemplateAntwoord(classificatie, json, bericht, NullLogger.Instance, Instellingen, Club);
        return (JObject.Parse(json), body);
    }

    [PostgresFact]
    public async Task Ac26_AfgelasteThuiswedstrijd_KrijgtVoorstellenMetVeld()
    {
        await WedstrijdAsync(_conn, Club, 9840001, new DateOnly(2026, 12, 5), "10:00", Team, "Tegenstander A", thuis: true, status: "Afgelast", competitie: "Onder 13");

        var (json, body) = await VerwerkAsync(Bericht("2026-12-05"));

        json.Value<bool?>("roosterVoorstellen").Should().BeTrue(json.ToString());
        var voorstellen = json["voorstellen"]!.ToList();
        voorstellen.Should().HaveCount(3, "hoogstens drie data, in rastervolgorde");
        voorstellen.Should().OnlyContain(v => v["VeldNaam"]!.ToString() == "Veld 1" && !v["ThuisclubBevestigt"]!.Value<bool>());
        var datums = voorstellen.Select(v => v["Datum"]!.ToString()).ToList();
        datums.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        body.Should().Contain("zaterdag 12 december 2026").And.Contain("Veld 1").And.Contain("de tegenstander moet hier nog mee akkoord gaan");
    }

    [PostgresFact]
    public async Task Ac26_Uitwedstrijd_KrijgtDatumsZonderVeld()
    {
        await WedstrijdAsync(_conn, Club, 9840002, new DateOnly(2026, 12, 12), "13:00", Team, "Tegenstander B", thuis: false, competitie: "Onder 13");

        var (json, body) = await VerwerkAsync(Bericht("2026-12-12"));

        json.Value<bool?>("roosterVoorstellen").Should().BeTrue(json.ToString());
        json["voorstellen"]!.Should().OnlyContain(v => v["VeldNaam"]!.Type == JTokenType.Null && v["ThuisclubBevestigt"]!.Value<bool>());
        body.Should().Contain("de thuisclub bevestigt veld en tijd");
    }

    [PostgresFact]
    public async Task Ac26_TweeWedstrijdenOpEenDag_VraagtOmVerduidelijking()
    {
        await WedstrijdAsync(_conn, Club, 9840003, new DateOnly(2027, 2, 13), "10:00", Team, "Tegenstander C", thuis: true, competitie: "Onder 13");
        await WedstrijdAsync(_conn, Club, 9840004, new DateOnly(2027, 2, 13), "14:00", Team, "Tegenstander D", thuis: false, soort: "beker", competitie: "Onder 13");

        var (json, body) = await VerwerkAsync(Bericht("2027-02-13"));

        json.Value<bool?>("wedstrijdVerduidelijking").Should().BeTrue(json.ToString());
        json["kandidaten"]!.Select(k => k["Tegenstander"]!.ToString()).Should().BeEquivalentTo("Tegenstander C", "Tegenstander D");
        body.Should().Contain("Tegenstander C").And.Contain("Tegenstander D");
    }

    [PostgresFact]
    public async Task GeenWedstrijdOpDatum_GeeftNietGevonden()
    {
        var (json, _) = await VerwerkAsync(Bericht("2027-02-20"));

        json.Value<bool?>("gevonden").Should().BeFalse();
    }

    private sealed class FakeTeamResolver : ITeamResolver
    {
        public Task<TeamResolutionResult> ResolveAsync(TeamResolutionRequest request)
            => Task.FromResult(new TeamResolutionResult(
                1, request.RuweTeamTekst, 1.0, Array.Empty<TeamCandidate>(), ResolutionBron.ExacteMatch));
    }
}
