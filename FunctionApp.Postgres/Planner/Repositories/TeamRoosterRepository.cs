using Npgsql;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Sync;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Planner.Repositories;

/// <summary>
/// Postgres-query's van het teamrooster (#2032): team, seizoenen, wedstrijden, synchronisatiejobs, programmahorizon
/// en de KNVB-kalender. Alleen query's en parameterbinding; alle beslislogica staat in <c>Planner.Shared</c> en
/// <c>Planner.Endpoints</c>. SQL Server-tegenhanger: <c>FunctionApp/Planner/SqlServerTeamRoosterPoort.cs</c>.
/// <para>
/// Identifiers zijn lowercase en ongequote (<c>docs/ARCHITECTUUR-DATABASE-TIERS.md</c> §3); elke
/// <c>@parameter</c> in de SQL wordt gebonden (een ongebonden parameter geeft bij Npgsql foutcode 42703,
/// "kolom bestaat niet", en wijst dus naar de code, niet naar het schema). De sleutelvergelijkingen op
/// teamnamen staan in <c>UPPER(...)</c> (#820) en gebruiken dezelfde schrijfwijzen als het bestaande teamschema.
/// </para>
/// </summary>
internal static partial class TeamRoosterRepository
{
    private const string HuisMatches = "his.matches";

    /// <summary>Het actieve team op id (voorkeur) of op naam/alias, of null.</summary>
    internal static async Task<RoosterTeam?> ZoekTeamAsync(string connectionString, string clubCode, int? teamId, string? teamNaam)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        var id = teamId ?? await PlannerMatchRepository.ZoekTeamIdAsync(conn, clubCode, teamNaam);
        if (id is null) return null;

        var teams = await LeesAsync(conn, @"
            SELECT teamid, teamnaam, leeftijdscategorie, categorie
              FROM public.teams
             WHERE clubcode = @clubcode AND teamid = @teamid AND isactief = TRUE",
            p => { p.AddWithValue("clubcode", clubCode); p.AddWithValue("teamid", id.Value); },
            r => new RoosterTeam(r.GetInt32(0), r.GetString(1), Tekst(r, 2), Tekst(r, 3)?.Trim()));
        return teams.FirstOrDefault();
    }

    /// <summary>Alle seizoenen van de club; de naam is "startjaar/eindjaar", zoals <c>PostgresSeasonHelper</c> hem maakt.</summary>
    internal static async Task<IReadOnlyList<SeizoenPeriode>> HaalSeizoenenOpAsync(string connectionString, string clubCode)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        return await LeesAsync(conn,
            "SELECT datefrom, dateuntil FROM public.clubseason WHERE clubcode = @clubcode ORDER BY datefrom",
            p => p.AddWithValue("clubcode", clubCode),
            r =>
            {
                var van = r.GetFieldValue<DateOnly>(0);
                var tot = r.GetFieldValue<DateOnly>(1);
                return new SeizoenPeriode($"{van.Year}/{tot.Year}", van, tot);
            });
    }

    /// <summary>
    /// Alle wedstrijden van het team tussen twee datums, elke status, thuis en uit (uit <c>his.matches</c>), plus de
    /// zelf geplande oefenwedstrijden (<c>planner.geplandewedstrijden</c>, zonder wedstrijdcode, zonder vervallen en
    /// geannuleerde rijen: een vervallen rij is al door de gesynchroniseerde wedstrijd vervangen).
    /// </summary>
    internal static async Task<IReadOnlyList<RoosterWedstrijd>> HaalWedstrijdenOpAsync(
        string connectionString, string clubCode, RoosterTeam team, DateOnly van, DateOnly totEnMet)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        var sleutels = PlannerMatchRepository.Vergelijkingssleutels(
            await PlannerMatchRepository.SchrijfwijzenVanTeamAsync(conn, clubCode, team.TeamId));

        var gesynchroniseerd = await LeesAsync(conn, $@"
            SELECT m.wedstrijdcode, m.kaledatum::date, m.aanvangstijd, m.thuisteam, m.uitteam, m.competitiesoort,
                   m.status, m.competitie, m.klasse, m.poule, m.veld, m.accommodatie, m.wedstrijd,
                   (SELECT CASE WHEN MIN(d.poulecode)=MAX(d.poulecode) THEN MIN(d.poulecode)::bigint END
                      FROM his.matchdetails d WHERE d.interncode=m.wedstrijdcode AND d.matchdate=m.kaledatum::date
                       AND {PostgresClubScope.HisFilter("d")}) AS poulecode
              FROM {HuisMatches} m
             WHERE m.kaledatum::date BETWEEN @van AND @tot
               AND UPPER(TRIM(m.teamnaam)) = ANY(@sleutels)
               AND {PostgresClubScope.HisFilter("m")}
             ORDER BY m.kaledatum::date, m.aanvangstijd",
            p => { BindBereik(p, van, totEnMet); p.AddWithValue("sleutels", sleutels); BindHis(p, clubCode); },
            r => VanSportlink(r, sleutels));

        // De wedstrijdnaam ("team - tegenstander") is dezelfde tekst als in de veldbezetting, zodat de
        // beschikbaarheidscheck deze oefenwedstrijd er later exact uit kan halen (OefenwedstrijdUitsluiting).
        var zelfGepland = await LeesAsync(conn, @"
            SELECT gw.datum, gw.aanvangstijd, gw.tegenstander, v.veldnaam,
                   COALESCE(gw.teamnaam, '') || ' - ' || COALESCE(gw.tegenstander, '')
              FROM planner.geplandewedstrijden gw
              LEFT JOIN public.velden v ON v.veldnummer = gw.veldnummer AND v.clubcode = @clubcode
             WHERE gw.datum BETWEEN @van AND @tot
               AND gw.status <> 'Geannuleerd' AND gw.isvervallen = FALSE
               AND UPPER(TRIM(gw.teamnaam)) = ANY(@sleutels)
               AND gw.clubcode = @clubcode",
            p => { BindBereik(p, van, totEnMet); p.AddWithValue("sleutels", sleutels); p.AddWithValue("clubcode", clubCode); },
            r => new RoosterWedstrijd(
                null, r.GetFieldValue<DateOnly>(0), r.IsDBNull(1) ? null : r.GetFieldValue<TimeOnly>(1), ThuisUit.Thuis,
                Tekst(r, 2) ?? "", WedstrijdSoort.Oefenwedstrijd, WedstrijdStatus.Gepland, null, null, null,
                Tekst(r, 3), null, Tekst(r, 4), true));

        return gesynchroniseerd.Concat(zelfGepland).OrderBy(w => w.Datum).ThenBy(w => w.Aanvang).ToList();
    }

    /// <summary>Afgeronde synchronisatiejobs van de club vanaf een moment, vertaald naar de datums die ze dekken.</summary>
    internal static async Task<IReadOnlyList<DekkingJob>> HaalDekkingJobsOpAsync(
        string connectionString, string clubCode, DateTimeOffset afgerondVanafUtc)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        return await LeesAsync(conn, @"
            SELECT COALESCE(startedat, createdat), completedat, weekoffsetfrom, weekoffsetto, status
              FROM public.syncjobs
             WHERE clubcode = @clubcode AND completedat IS NOT NULL AND completedat >= @vanaf
             ORDER BY completedat",
            p => { p.AddWithValue("clubcode", clubCode); p.AddWithValue("vanaf", afgerondVanafUtc.UtcDateTime); },
            r => DekkingJobVertaling.Van(
                r.GetFieldValue<DateTimeOffset>(0), r.GetFieldValue<DateTimeOffset>(1), r.GetInt32(2), r.GetInt32(3), Tekst(r, 4)));
    }

    /// <summary>
    /// De laatste datum met een thuiswedstrijd van de club (geen oefenwedstrijd, niet afgelast) in de Sportlink-kopie.
    /// "Thuis" is hetzelfde criterium als in de veldbezetting (<c>planner.alle_wedstrijden_op_veld_ruw</c>): de
    /// accommodatie van de wedstrijd bevat de accommodatie van de club. Zonder ingestelde accommodatie: null.
    /// </summary>
    internal static async Task<DateOnly?> HaalClubProgrammaHorizonAsync(string connectionString, string clubCode)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        var datums = await LeesAsync(conn, $@"
            SELECT MAX(m.kaledatum::date)
              FROM {HuisMatches} m
              JOIN public.appsettings a ON a.clubcode = @clubcode
             WHERE COALESCE(a.accommodatie, '') <> ''
               AND m.accommodatie LIKE '%' || a.accommodatie || '%'
               AND UPPER(TRIM(COALESCE(m.status, ''))) <> 'AFGELAST'
               AND LOWER(COALESCE(m.competitiesoort, '')) NOT LIKE '%oefen%'
               AND {PostgresClubScope.HisFilter("m")}",
            p => BindHis(p, clubCode),
            r => r.IsDBNull(0) ? (DateOnly?)null : r.GetFieldValue<DateOnly>(0));
        return datums.FirstOrDefault();
    }

    /// <summary>De kalender van seizoen + regio + spoor, of null als er geen versierij is (kalender ontbreekt).</summary>
    internal static async Task<SpoorKalender?> HaalKalenderOpAsync(string connectionString, string seizoen, string regio, string spoor)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        void Sleutel(NpgsqlParameterCollection p)
        {
            p.AddWithValue("seizoen", seizoen);
            p.AddWithValue("regio", regio);
            p.AddWithValue("spoor", spoor);
        }

        var versies = await LeesAsync(conn,
            "SELECT status, startdatum, bronversie FROM public.knvbkalenderversie WHERE seizoen = @seizoen AND regio = @regio AND spoor = @spoor",
            Sleutel,
            r => (Status: KalenderStatusVan(r.GetString(0)),
                  Start: r.IsDBNull(1) ? (DateOnly?)null : r.GetFieldValue<DateOnly>(1), Bron: Tekst(r, 2)));
        if (versies.Count == 0 || versies[0].Status is not { } status)
            return null;

        var dagen = await LeesAsync(conn,
            "SELECT datum, dagtype, fase FROM public.knvbkalenderspoordag WHERE seizoen = @seizoen AND regio = @regio AND spoor = @spoor ORDER BY datum",
            Sleutel,
            r => new SpoorDag(r.GetFieldValue<DateOnly>(0), DagtypeVan(r.GetString(1)), r.IsDBNull(2) ? null : (int)r.GetInt16(2)));
        return new SpoorKalender(seizoen, regio, spoor, status, versies[0].Start, versies[0].Bron, dagen);
    }

    /// <summary>Een onbekende statustekst telt als "geen kalender": nooit raden.</summary>
    private static KalenderStatus? KalenderStatusVan(string status) => status switch
    {
        "gecontroleerd" => KalenderStatus.Gecontroleerd,
        "concept" => KalenderStatus.Concept,
        "alleen-startdatum" => KalenderStatus.AlleenStartdatum,
        _ => null,
    };

    private static KalenderDagtype DagtypeVan(string dagtype) => dagtype switch
    {
        "Beker" => KalenderDagtype.Beker,
        "Inhaal" => KalenderDagtype.Inhaal,
        "InhaalOfBeker" => KalenderDagtype.InhaalOfBeker,
        "Vrij" => KalenderDagtype.Vrij,
        "NC" => KalenderDagtype.Nacompetitie,
        _ => KalenderDagtype.Competitie,
    };

    private static RoosterWedstrijd VanSportlink(NpgsqlDataReader r, string[] sleutels)
    {
        var thuis = (Tekst(r, 3) ?? "").Trim();
        var uit = (Tekst(r, 4) ?? "").Trim();
        var isThuis = sleutels.Contains(thuis.ToUpperInvariant());
        return new RoosterWedstrijd(
            r.IsDBNull(0) ? null : r.GetInt64(0), r.GetFieldValue<DateOnly>(1), TijdVan(Tekst(r, 2)),
            isThuis ? ThuisUit.Thuis : ThuisUit.Uit, isThuis ? uit : thuis,
            SportlinkWedstrijdVertaling.Soort(Tekst(r, 5)), SportlinkWedstrijdVertaling.Status(Tekst(r, 6)),
            Tekst(r, 7), Tekst(r, 8), Tekst(r, 9), Tekst(r, 10)?.Trim(), Tekst(r, 11), Tekst(r, 12), false)
            { PouleCode = r.IsDBNull(13) ? null : r.GetInt64(13) };
    }

    private static TimeOnly? TijdVan(string? tekst) => TimeOnly.TryParse(tekst?.Trim(), out var tijd) ? tijd : null;

    private static string? Tekst(NpgsqlDataReader r, int kolom) => r.IsDBNull(kolom) ? null : r.GetString(kolom);

    /// <summary>De twee parameters die <see cref="PostgresClubScope.HisFilter"/> nodig heeft.</summary>
    private static void BindHis(NpgsqlParameterCollection p, string clubCode)
    {
        p.AddWithValue("clubcode", clubCode);
        p.AddWithValue("primaireclubcode", PostgresClubScope.Primary);
    }

    private static void BindBereik(NpgsqlParameterCollection p, DateOnly van, DateOnly tot)
    {
        p.AddWithValue("van", van);
        p.AddWithValue("tot", tot);
    }

    /// <summary>Voert een SELECT uit en vertaalt elke rij; houdt de lees-boilerplate op één plek.</summary>
    internal static async Task<List<T>> LeesAsync<T>(
        NpgsqlConnection conn, string sql, Action<NpgsqlParameterCollection> bind, Func<NpgsqlDataReader, T> map, NpgsqlTransaction? tx = null)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        bind(cmd.Parameters);
        await using var reader = await cmd.ExecuteReaderAsync();
        var resultaat = new List<T>();
        while (await reader.ReadAsync())
            resultaat.Add(map(reader));
        return resultaat;
    }
}
