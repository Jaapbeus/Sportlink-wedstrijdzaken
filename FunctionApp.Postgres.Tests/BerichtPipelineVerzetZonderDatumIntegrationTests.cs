using Database.Postgres;
using Database.Postgres.Tests;
using AwesomeAssertions;
using FunctionApp.Postgres;
using FunctionApp.Postgres.Email;
using FunctionApp.Postgres.Processing;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using Npgsql;
using Planner.Shared.Email;
using Planner.Shared.TeamResolution;
using Planner.Shared;
using Xunit;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// End-to-end pipeline-scenario voor het "verzet zonder datum"-pad (#561/#1141) —
/// <see cref="BerichtPipeline.VerwerkMetPlannerAsync"/> +
/// <see cref="BerichtPipeline.BouwTemplateAntwoord"/> samen, zoals ze ook door
/// <c>EmailTestFunction</c>/<c>EmailProcessorFunction</c> worden aangeroepen. Er bestaat geen
/// equivalente test op de SQL Server-tier om te porten (het #561-pad heeft daar nooit een
/// geautomatiseerde test gekregen) — deze klasse is daarom nieuw geschreven, gemodelleerd naar het
/// bestaande zoekvolgorde-/opstellingspatroon van <see cref="PlannerMatchOpponentLookupIntegrationTests"/>.
///
/// <para>
/// <b>Team-resolutie via een vaste fake, geen echte kandidatenlijst</b>: <see cref="FakeTeamResolver"/>
/// lost elke aanvraag onmiddellijk op naar zichzelf. Dat isoleert deze test van
/// <c>TeamResolver</c>/<c>TeamCandidateRepository</c>'s eigen matching-logica (al gedekt door
/// <c>TeamCanonicalisatieIntegrationTests</c> e.a.) — hier gaat het om de KNVB-bijlage-orkestratie
/// ná teamherkenning, niet om teamherkenning zelf.
/// </para>
///
/// <para>
/// Voor de PDF-proeven staat de klok vast in seizoen 2026/2027 en worden de echte meegeleverde kalenders gelezen.
/// De proef zonder clubkalender gebruikt een ruim testseizoen rond de actuele datum.
/// Alle teams, wedstrijden en seizoenen horen bij de eigen testclub.
/// </para>
///
/// <para>Zie <see cref="PostgresSyncFixtureIntegrationTests"/> voor de lokale containeropzet.</para>
/// </summary>
public class BerichtPipelineVerzetZonderDatumIntegrationTests : IAsyncLifetime
{
    private const string Club = "verzetzonderdatum";
    private const string Accommodatie = "Sportpark VZD Test";
    private const string Team = "JO13-1";
    private const string Regio = "West";
    private const string SeizoenNaam = "1901-9998";
    private const int DeadlineDagen = 8;
    private Func<DateTimeOffset>? _origineleKlok;

    private static string ConnectionString => PostgresTestEnvironment.ConnectionStringOrNull
        ?? throw new InvalidOperationException(
            $"{PostgresTestEnvironment.ConnectionStringEnvVar} niet gezet — zie klasse-doc-comment.");

    public async Task InitializeAsync()
    {
        await HisTabelVorm.ZorgVoorProductievormAsync(ConnectionString, KnownEntities.Teams, KnownEntities.Matches, KnownEntities.MatchDetails);
        PostgresAppSettings.SetForTests("clubCode", Club);

        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();

        foreach (var sql in new[]
        {
            "DELETE FROM his.matches WHERE clubcode = @club",
            "DELETE FROM his.teams WHERE clubcode = @club",
            "DELETE FROM public.teams WHERE clubcode = @club",
            "DELETE FROM public.appsettings WHERE clubcode = @club",
            "DELETE FROM public.speeltijden WHERE clubcode = @club",
            "DELETE FROM public.knvbkalenderdag WHERE seizoen = @seizoen",
            "DELETE FROM public.clubseason WHERE clubcode = @club",
        })
            await ExecAsync(conn, sql, ("club", Club), ("seizoen", $"{1901}/{9998}"));

        await ExecAsync(conn,
            "INSERT INTO public.appsettings (clubcode, syncenabled, accommodatie) VALUES (@club, true, @acc)",
            ("club", Club), ("acc", Accommodatie));

        // FindMatchAsync's LEFT JOIN public.speeltijden vereist een rij voor de leeftijdscategorie
        // van het team ('JO13'), anders gooit MapZoekWedstrijdResponse "Speelduur niet
        // geconfigureerd" — zelfde precedent als PlannerMatchOpponentLookupIntegrationTests.
        await ExecAsync(conn,
            "INSERT INTO public.speeltijden (leeftijd, veldafmeting, wedstrijdtotaal, clubcode) VALUES ('JO13', 1.00, 60, @club) ON CONFLICT DO NOTHING",
            ("club", Club));

        await ExecAsync(conn,
            "INSERT INTO public.clubseason (clubcode, name, datefrom, dateuntil) VALUES (@club, @naam, @van, @tot)",
            ("club", Club), ("naam", SeizoenNaam), ("van", new DateTime(1901, 1, 1)), ("tot", new DateTime(9998, 1, 1)));

        var genormaliseerd = TeamNaamNormalisatie.NormaliseerVoorVergelijking(Team, Club);
        await ExecAsync(conn,
            "INSERT INTO public.teams (clubcode, teamnaam, teamnaamgenormaliseerd) VALUES (@club, @team, @genorm)",
            ("club", Club), ("team", Team), ("genorm", genormaliseerd));
    }

    public async Task DisposeAsync()
    {
        if (_origineleKlok is not null) BerichtPipeline.HerplanKlok = _origineleKlok;
        PostgresAppSettings.ResetForTests();

        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        foreach (var sql in new[]
        {
            "DELETE FROM his.matches WHERE clubcode = @club",
            "DELETE FROM his.teams WHERE clubcode = @club",
            "DELETE FROM public.teams WHERE clubcode = @club",
            "DELETE FROM public.appsettings WHERE clubcode = @club",
            "DELETE FROM public.speeltijden WHERE clubcode = @club",
            "DELETE FROM public.knvbkalenderdag WHERE seizoen = @seizoen",
            "DELETE FROM public.clubseason WHERE clubcode = @club",
        })
            await ExecAsync(conn, sql, ("club", Club), ("seizoen", $"{1901}/{9998}"));
    }

    [PostgresTheory]
    [InlineData(null, null, "West")]
    [InlineData("Oost", null, "Oost")]
    [InlineData(null, "sportlink", null)]
    [InlineData("Oost", "clubstandaard", "West")]
    public async Task TegenstanderZonderGewensteDatum_MarkeertBijlageEnGeeftHetRoosterAntwoord(
        string? wedstrijdRegio, string? regioKeuze, string? verwachteBijlage)
    {
        await using var instellingenConn = new NpgsqlConnection(ConnectionString);
        await instellingenConn.OpenAsync();
        await ExecAsync(instellingenConn, "UPDATE public.appsettings SET knvbstandaardregio=@regio WHERE clubcode=@club",
            ("regio", Regio), ("club", Club));
        _origineleKlok = BerichtPipeline.HerplanKlok;
        BerichtPipeline.HerplanKlok = () => new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        var wedstrijdDatum = new DateOnly(2027, 1, 23);
        await ZetMatchAsync(wedstrijdDatum, "10:00");

        await ZetFasenVoorHerplanmailAsync(instellingenConn, wedstrijdRegio, regioKeuze);

        var classificatie = new BerichtClassificatie
        {
            Type = VerzoekType.HerplanVerzoek,
            TeamNaam = Team,
            Datum = wedstrijdDatum.ToString("yyyy-MM-dd"),
            NamensWie = NamensWie.Tegenstander,
            GewensteDatum = null,
        };
        var bericht = new InkomendBericht
        {
            MessageId = "msg-1", Afzender = "tegenstander@allstars-fc.test", AfzenderNaam = "Frenkie",
            Onderwerp = "Verzoek tot verzetten", OntvangstDatum = DateTime.UtcNow,
        };
        var clubSettings = new ClubAppSettingsSnapshot(
            PlannerAfzenderNaam: "VZD Testclub", CoordinatorNaam: null, CoordinatorFunctie: null, EmailVoetnoot: null,
            HerplanDeadlineDagen: DeadlineDagen, KnvbPdfBijlageIngeschakeld: true, KnvbStandaardRegio: Regio);

        var responseJson = await BerichtPipeline.VerwerkMetPlannerAsync(
            classificatie, bericht, NullLogger.Instance, new FakeTeamResolver(), Club, clubSettings);

        // Zonder verder gepubliceerd programma kan de planner geen alternatieve datum bevestigen.
        var response = JObject.Parse(responseJson);
        response["roosterGeenVoorstellen"]?.ToObject<bool>().Should().BeTrue(
            "een tegenstander zonder concrete gewenste datum krijgt het antwoord uit het teamrooster, niet meer het #561-voorzetpad");

        classificatie.VoegKnvbPdfBijlageToe.Should().Be(verwachteBijlage is not null);
        classificatie.KnvbBijlageRegio.Should().Be(verwachteBijlage);
        classificatie.KnvbBijlageSeizoen.Should().Be(verwachteBijlage is null ? null : "2026/2027");
        if (classificatie.VoegKnvbPdfBijlageToe)
        {
            var pdf = await KnvbPdfService.GetKalenderPdfAsync(classificatie.KnvbBijlageRegio!,
                classificatie.KnvbBijlageSeizoen!, NullLogger.Instance);
            pdf.Should().NotBeNull();
            pdf!.Bestandsnaam.Should().Be($"speeldagenkalender-veld-{verwachteBijlage!.ToLowerInvariant()}-2026-2027.pdf");
            pdf.Inhoud.AsSpan().StartsWith("%PDF-"u8).Should().BeTrue();
        }

        var (_, body) = await BerichtPipeline.BouwTemplateAntwoord(
            classificatie, responseJson, bericht, NullLogger.Instance, clubSettings, Club);

        if (verwachteBijlage is not null)
            body.Should().Contain("KNVB-speeldagenkalender");
        else
            body.Should().NotContain("KNVB-speeldagenkalender");
        body.Should().Contain("nog geen datum automatisch voorstellen");
    }

    [PostgresFact]
    public async Task GeenKnvbStandaardRegio_GeeftHetRoosterAntwoordZonderBijlage()
    {
        var vandaag = NederlandseBedrijfsKlok.Vandaag();
        var wedstrijdDatum = vandaag.AddDays(60);
        await ZetMatchAsync(wedstrijdDatum, "10:00");

        var classificatie = new BerichtClassificatie
        {
            Type = VerzoekType.HerplanVerzoek,
            TeamNaam = Team,
            Datum = wedstrijdDatum.ToString("yyyy-MM-dd"),
            NamensWie = NamensWie.Tegenstander,
            GewensteDatum = null,
        };
        var bericht = new InkomendBericht
        {
            MessageId = "msg-2", Afzender = "tegenstander@allstars-fc.test", AfzenderNaam = "Frenkie",
            Onderwerp = "Verzoek tot verzetten", OntvangstDatum = DateTime.UtcNow,
        };
        // Bewust GEEN KnvbStandaardRegio — noch via clubSettings, noch via de procesbrede cache
        // (ResetForTests in InitializeAsync/DisposeAsync houdt PostgresAppSettings leeg).
        var clubSettings = new ClubAppSettingsSnapshot(
            PlannerAfzenderNaam: "VZD Testclub", CoordinatorNaam: null, CoordinatorFunctie: null, EmailVoetnoot: null,
            HerplanDeadlineDagen: DeadlineDagen, KnvbPdfBijlageIngeschakeld: true, KnvbStandaardRegio: null);

        var responseJson = await BerichtPipeline.VerwerkMetPlannerAsync(
            classificatie, bericht, NullLogger.Instance, new FakeTeamResolver(), Club, clubSettings);

        var response = JObject.Parse(responseJson);
        response["roosterGeenVoorstellen"]?.ToObject<bool>().Should().BeTrue();
        response["verzetZonderDatum"].Should().BeNull("het oude voorzetpad bestaat niet meer");
        classificatie.VoegKnvbPdfBijlageToe.Should().BeFalse();
    }

    // ── opstelling ─────────────────────────────────────────────────────────

    private static async Task ZetFasenVoorHerplanmailAsync(NpgsqlConnection conn, string? wedstrijdRegio, string? keuze)
    {
        const string ander = "JO13-2";
        await ExecAsync(conn, """
            UPDATE public.clubseason SET name='2026-2027',datefrom='2026-07-01',dateuntil='2027-06-30' WHERE clubcode=@club;
            UPDATE his.matches SET competitie='Onder 13 (2e fase)', klasse='1e klasse'
             WHERE clubcode=@club AND wedstrijdcode=9500001;
            INSERT INTO public.teams (clubcode,teamnaam,teamnaamgenormaliseerd) VALUES (@club,@ander,@ander);
            INSERT INTO public.teamfaseindeling
                (clubcode,teamid,seizoen,deelnamesleutel,versie,teamcode,competitie,klasse,fase,categorie,
                 categoriebron,kalenderregio,regiobron,definitief,geldigvanafutc,signatuur)
            SELECT @club,t.teamid,f.seizoen,'fase-' || f.nr,1,t.teamid,'Onder 13 (' || f.nr || 'e fase)',
                   '1e klasse',f.nr,'B','sportlink',NULLIF(f.regio,''),CASE WHEN f.regio='' THEN 'onbekend' ELSE 'sportlink' END,
                   true,'2020-01-01T04:00:00Z','test'
              FROM (VALUES (@team,'2026/2027',2,@regio), (@team,'2026/2027',3,'Noord'),
                           (@team,'2025/2026',2,'Zuid'), (@ander,'2026/2027',2,'Zuid')) AS f(naam,seizoen,nr,regio)
              JOIN public.teams t ON t.clubcode=@club AND t.teamnaam=f.naam
            """, ("club", Club), ("team", Team), ("ander", ander), ("regio", wedstrijdRegio ?? ""));
        if (keuze is not null)
            await ExecAsync(conn, """
                INSERT INTO public.teamfasekeuze (clubcode,teamid,seizoen,regiokeuze)
                SELECT @club,teamid,'2026/2027',@keuze FROM public.teams WHERE clubcode=@club AND teamnaam=@team
                """, ("club", Club), ("team", Team), ("keuze", keuze));
    }

    private async Task ZetMatchAsync(DateOnly datum, string aanvang)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await ExecAsync(conn, @"
            INSERT INTO his.matches (wedstrijdcode, kaledatum, aanvangstijd, veld, teamnaam, wedstrijd, accommodatie, status, clubcode, mta_inserted, mta_modified)
            VALUES (9500001, @datum, @aanvang, 'veld 1', @team, @wedstrijd, @acc, 'Te spelen', @club, NOW(), NOW())",
            ("datum", datum.ToDateTime(TimeOnly.MinValue)), ("aanvang", aanvang), ("team", Team),
            ("wedstrijd", $"{Team} - SV Tegenstander"), ("acc", Accommodatie), ("club", Club));

        await ExecAsync(conn, @"
            INSERT INTO his.teams (teamcode, lokaleteamcode, poulecode, teamnaam, leeftijdscategorie, clubcode, mta_inserted, mta_modified)
            SELECT 9500001, 9500001, 9500001, @team, 'JO13', @club, NOW(), NOW()
            WHERE NOT EXISTS (SELECT 1 FROM his.teams WHERE teamnaam = @team AND clubcode = @club)",
            ("team", Team), ("club", Club));
    }

    private static async Task ExecAsync(NpgsqlConnection conn, string sql, params (string Naam, object Waarde)[] parameters)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (naam, waarde) in parameters) cmd.Parameters.AddWithValue(naam, waarde);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Lost elke aanvraag onmiddellijk op naar zichzelf — zie klassekop.</summary>
    private sealed class FakeTeamResolver : ITeamResolver
    {
        public Task<TeamResolutionResult> ResolveAsync(TeamResolutionRequest request)
            => Task.FromResult(new TeamResolutionResult(
                1, request.RuweTeamTekst, 1.0, Array.Empty<TeamCandidate>(), ResolutionBron.ExacteMatch));
    }
}
