using Database.Postgres;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Planner;
using Npgsql;
using Planner.Shared;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// Gedeelde opstelling van de teamrooster-integratietests (#2032): een schone club met velden, speeltijden,
/// teams, wedstrijden en een seizoen, tegen de eigen wegwerpdatabase (zie <see cref="PostgresSyncFixtureIntegrationTests"/>).
/// <para>
/// Alle datums zijn vast en liggen in 2099 (een seizoen 2098/2099), nooit relatief aan vandaag: de bestaande
/// beschikbaarheidscheck weigert datums in het verleden en een testdatum die "ver genoeg vooruit" is, verloopt
/// vroeg of laat. De zaterdagen hieronder zijn gecontroleerd op weekdag.
/// </para>
/// </summary>
internal static class TeamRoosterTestData
{
    internal const string Accommodatie = "Sportpark Allstars";
    internal const string Seizoen = "2098/2099";
    internal static readonly DateOnly SeizoenVan = new(2098, 7, 1);
    internal static readonly DateOnly SeizoenTot = new(2099, 6, 30);

    // Zaterdagen in 2099.
    internal static readonly DateOnly Za1 = new(2099, 1, 10);
    internal static readonly DateOnly Za2 = new(2099, 1, 17);
    internal static readonly DateOnly Za3 = new(2099, 1, 24);
    internal static readonly DateOnly Za4 = new(2099, 1, 31);
    internal static readonly DateOnly Za5 = new(2099, 2, 7);

    private static int _hisTeamTeller = 9700;

    internal static string ConnectionString => PostgresTestEnvironment.ConnectionStringOrNull
        ?? throw new InvalidOperationException($"{PostgresTestEnvironment.ConnectionStringEnvVar} niet gezet.");

    private static readonly HashSet<string> UitgezetteClubs = [];

    private static readonly string[] OpruimSql =
    [
        "DELETE FROM planner.geplandewedstrijden WHERE clubcode = @club",
        "DELETE FROM his.matches WHERE clubcode = @club",
        "DELETE FROM his.matchdetails WHERE clubcode = @club",
        "DELETE FROM his.teams WHERE clubcode = @club",
        "DELETE FROM public.teamaliassen WHERE clubcode = @club",
        "DELETE FROM public.teamsnipperdag WHERE clubcode = @club",
        "DELETE FROM public.poulespeelschema WHERE clubcode = @club",
        "DELETE FROM public.teams WHERE clubcode = @club",
        "DELETE FROM public.teamregels WHERE clubcode = @club",
        "DELETE FROM public.veldtraining WHERE clubcode = @club",
        "DELETE FROM public.veldbeschikbaarheid WHERE clubcode = @club",
        "DELETE FROM public.velden WHERE clubcode = @club",
        "DELETE FROM public.speeltijden WHERE clubcode = @club",
        "DELETE FROM public.syncjobs WHERE clubcode = @club",
        "DELETE FROM public.clubseason WHERE clubcode = @club",
        "DELETE FROM public.appsettingsaudit WHERE clubcode = @club",
        "DELETE FROM public.appsettings WHERE clubcode = @club",
    ];

    /// <summary>
    /// Ruimt de testclubs op na een testklasse, zodat een volgende klasse niet over hun (syncenabled) instellingenrij
    /// struikelt, en wist de procesbrede instellingencache.
    /// </summary>
    internal static void RuimOp(params string[] clubs)
    {
        PostgresAppSettings.ResetForTests();
        using var conn = new NpgsqlConnection(ConnectionString);
        conn.Open();
        foreach (var club in clubs)
            foreach (var sql in OpruimSql)
            {
                using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("club", club);
                cmd.ExecuteNonQuery();
            }

        foreach (var uitgezet in UitgezetteClubs)
        {
            using var aanzetten = new NpgsqlCommand("UPDATE public.appsettings SET syncenabled = TRUE WHERE clubcode = @club", conn);
            aanzetten.Parameters.AddWithValue("club", uitgezet);
            aanzetten.ExecuteNonQuery();
        }
        UitgezetteClubs.Clear();
    }

    /// <summary>Maakt de club schoon en zet de basis: appsettings, seizoen, speeltijd JO13 (60 min). Zet ook de primaire clubcode.</summary>
    internal static async Task<NpgsqlConnection> OpenSchoonAsync(string club, string speeldag = "zaterdag", string? regio = null)
    {
        await HisTabelVorm.ZorgVoorProductievormAsync(ConnectionString, KnownEntities.Teams, KnownEntities.Matches, KnownEntities.MatchDetails);
        PostgresAppSettings.SetForTests("clubCode", club);

        await using (var setup = new NpgsqlConnection(ConnectionString))
        {
            await setup.OpenAsync();
            await using var view = new NpgsqlCommand(PostgresPlannerViewGenerator.CreateView, setup);
            await view.ExecuteNonQueryAsync();
        }

        var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        // De planner-view (planner.alle_wedstrijden_op_veld_ruw) leest de accommodatie van de EERSTE syncenabled club: deze
        // club moet de enige zijn, anders filtert de view op de accommodatie van een club van een eerdere testklasse.
        // De clubs die hier worden uitgezet, zet RuimOp weer aan: andere testklassen leunen op een syncenabled rij.
        await using (var uitzetten = new NpgsqlCommand(
            "UPDATE public.appsettings SET syncenabled = FALSE WHERE clubcode <> @club AND syncenabled RETURNING clubcode", conn))
        {
            uitzetten.Parameters.AddWithValue("club", club);
            await using var gelezen = await uitzetten.ExecuteReaderAsync();
            while (await gelezen.ReadAsync())
                UitgezetteClubs.Add(gelezen.GetString(0));
        }
        foreach (var sql in OpruimSql)
            await ExecAsync(conn, sql, ("club", club));

        await ExecAsync(conn, @"
            INSERT INTO public.appsettings (clubcode, syncenabled, accommodatie, sportlinkapiurl, sportlinkclientid, speeldag, knvbstandaardregio)
            VALUES (@club, true, @accommodatie, 'x', 'x', @speeldag, @regio)",
            ("club", club), ("accommodatie", Accommodatie), ("speeldag", speeldag), ("regio", (object?)regio ?? DBNull.Value));
        await ExecAsync(conn, "INSERT INTO public.clubseason (clubcode, name, datefrom, dateuntil) VALUES (@club, '2098-2099', @van, @tot)",
            ("club", club), ("van", SeizoenVan), ("tot", SeizoenTot));
        await ExecAsync(conn,
            "INSERT INTO public.speeltijden (leeftijd, veldafmeting, wedstrijdtotaal, clubcode) VALUES ('JO13', 1.00, 60, @club)", ("club", club));
        return conn;
    }

    /// <summary>Een veld dat op zaterdag van 08:00 tot 20:00 beschikbaar is.</summary>
    internal static async Task VeldAsync(NpgsqlConnection conn, string club, int nummer, string naam)
    {
        await ExecAsync(conn, @"
            INSERT INTO public.velden (veldnummer, veldnaam, actief, clubcode, veldtype, heeftkunstlicht)
            VALUES (@nummer, @naam, true, @club, 'kunstgras', true)", ("nummer", nummer), ("naam", naam), ("club", club));
        await ExecAsync(conn, @"
            INSERT INTO public.veldbeschikbaarheid (veldnummer, dagvanweek, beschikbaarvanaf, beschikbaartot, gebruikzonsondergang, clubcode, periodeid)
            VALUES (@nummer, 6, '08:00', '20:00', false, @club, NULL)", ("nummer", nummer), ("club", club));
    }

    /// <summary>Een actief team in <c>public.teams</c> (en <c>his.teams</c>, voor de leeftijdscategorie in de veldbezetting).</summary>
    internal static async Task<int> TeamAsync(NpgsqlConnection conn, string club, string naam, string leeftijd = "JO13", string? categorie = null)
    {
        await ExecAsync(conn, @"
            INSERT INTO public.teams (clubcode, teamnaam, teamnaamgenormaliseerd, leeftijdscategorie, categorie, isactief)
            VALUES (@club, @naam, @sleutel, @leeftijd, @categorie, true)",
            ("club", club), ("naam", naam), ("sleutel", TeamNaamNormalisatie.NormaliseerVoorVergelijking(naam, club)),
            ("leeftijd", leeftijd), ("categorie", (object?)categorie ?? DBNull.Value));
        var code = Interlocked.Increment(ref _hisTeamTeller);
        // De sleutel (teamcode, lokaleteamcode, poulecode) is niet clubgescoped: ruim een rij van een eerdere run op.
        await ExecAsync(conn, "DELETE FROM his.teams WHERE teamcode = @code", ("code", code));
        await ExecAsync(conn, @"
            INSERT INTO his.teams (teamcode, lokaleteamcode, poulecode, teamnaam, leeftijdscategorie, clubcode, mta_inserted, mta_modified)
            VALUES (@code, @code, @code, @naam, 'Onder 13', @club, NOW(), NOW())", ("code", code), ("naam", naam), ("club", club));
        return await ScalarAsync<int>(conn, "SELECT teamid FROM public.teams WHERE clubcode = @club AND teamnaam = @naam", ("club", club), ("naam", naam));
    }

    /// <summary>Een Sportlink-wedstrijd van <paramref name="eigenTeam"/> (thuis of uit) in <c>his.matches</c>.</summary>
    internal static Task WedstrijdAsync(
        NpgsqlConnection conn, string club, long code, DateOnly datum, string tijd, string eigenTeam, string tegenstander, bool thuis,
        string soort = "regulier", string status = "Te spelen", string? competitie = "Onder 13 (2e fase)", string veld = "veld 1")
        => ExecAsync(conn, @"
            INSERT INTO his.matches (wedstrijdcode, kaledatum, aanvangstijd, thuisteam, uitteam, competitiesoort, status, competitie, klasse, poule,
                                     veld, accommodatie, wedstrijd, teamnaam, clubcode, mta_inserted, mta_modified)
            VALUES (@code, @datum, @tijd, @thuisteam, @uitteam, @soort, @status, @competitie, '1e klasse', 'Poule 1',
                    @veld, @accommodatie, @thuisteam || ' - ' || @uitteam, @eigen, @club, NOW(), NOW())",
            ("code", code), ("datum", datum.ToString("yyyy-MM-dd")), ("tijd", tijd),
            ("thuisteam", thuis ? eigenTeam : tegenstander), ("uitteam", thuis ? tegenstander : eigenTeam),
            ("soort", soort), ("status", status), ("competitie", (object?)competitie ?? DBNull.Value), ("veld", veld),
            ("accommodatie", thuis ? Accommodatie : "Sportpark Elders"), ("eigen", eigenTeam), ("club", club));

    internal static async Task ExecAsync(NpgsqlConnection conn, string sql, params (string Naam, object Waarde)[] parameters)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (naam, waarde) in parameters) cmd.Parameters.AddWithValue(naam, waarde);
        await cmd.ExecuteNonQueryAsync();
    }

    internal static async Task<T> ScalarAsync<T>(NpgsqlConnection conn, string sql, params (string Naam, object Waarde)[] parameters)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (naam, waarde) in parameters) cmd.Parameters.AddWithValue(naam, waarde);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }
}
