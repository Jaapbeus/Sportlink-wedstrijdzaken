using FunctionApp.Postgres.Planner.Repositories;
using Microsoft.Extensions.Logging;
using Planner.Shared;
using System.Data;
using System.Globalization;
using Npgsql;
using Planner.Shared.Deel;
using Planner.Shared.Planning;

namespace FunctionApp.Postgres.Planner;

// IVeldbezettingRegel (#1363): de gedeelde PDF-export leest deze regel zonder eigen mapping per tier.
internal sealed record VeldbezettingItem(
    long? WedstrijdCode, string Wedstrijd, string TeamNaam, string? Uitteam,
    string? AanvangsTijd, string? Veld, string? Competitiesoort, string? LeeftijdsCategorie,
    int DuurMinuten, decimal Veldafmeting,
    string? Tegenstander = null, bool NietInSportlink = false, string? Bron = null,
    // #1915: koppelsleutels naar de Sportlink-veldplanner. Alleen intern: ze staan niet in het API-antwoord.
    [property: System.Text.Json.Serialization.JsonIgnore] long? Wedstrijdnummer = null,
    [property: System.Text.Json.Serialization.JsonIgnore] string? PublicMatchId = null,
    // #2022: het wedstrijdnummer is die dag niet eenduidig en de regel heeft geen geverifieerd PublicMatchId: de Planning verbergt de
    // knoppen die dat ID opzoeken. SportlinkDeeplinkId is dan alleen gevuld voor een regel die aan een Sportlink-blok gekoppeld is.
    bool NummerDubbel = false, string? SportlinkDeeplinkId = null) : IVeldbezettingRegel;

/// <summary>
/// Coördineert de Postgres-dataopslag en de gedeelde planningslogica voor AutoPlan en het toepassen
/// van een planning (#888). De endpoint- en tiergrenzen staan in
/// <c>docs/ARCHITECTUUR-DATABASE-TIERS.md</c> §42.
///
/// <para>
/// <b>De planningsregels zelf staan niet hier maar in <see cref="AutoPlanRegels"/></b>
/// (<c>Planner.Shared</c>): de rangorde regels → voorkeuren → defaults (#666), de sorteersleutels
/// en de voorkeurstatus zijn pure rekenlogica zonder tier-afhankelijkheid. Deze klasse is de
/// orchestratie eromheen: data ophalen, de gedeelde <see cref="FieldScheduler"/> voeden, en het
/// resultaat naar de wire-DTO's schrijven.
/// </para>
///
/// <para>
/// <b>Bewust géén <c>ToDictionary(w =&gt; w, …)</c> op de wedstrijden.</b> Het SQL Server-origineel
/// bouwt een dictionary met de wedstrijd zelf als sleutel; dat is daar veilig omdat
/// <c>WedstrijdRaw</c> een class is (referentie-gelijkheid). Op deze tier is
/// <see cref="WedstrijdRaw"/> een <c>record</c> met waarde-gelijkheid: twee wedstrijden met
/// identieke velden zouden dan dezelfde sleutel zijn en de dictionary gooit een
/// <see cref="ArgumentException"/>. Hier wordt daarom een lijst van paren gesorteerd.
/// <br/>
/// <b>Eerlijk over de reikwijdte:</b> vandaag is die botsing niet bereikbaar — de query selecteert
/// <c>wedstrijdcode</c>, en <c>his.matches</c> heeft daar een unieke business key op, dus twee
/// records verschillen altijd in minstens dat veld. Dit is dus een defensieve keuze, geen
/// bugfix: hij hangt niet af van een invariant die drie lagen verderop staat en die een
/// toekomstige wijziging in de SELECT (een kolom laten vallen) stilzwijgend zou breken.
/// </para>
/// </summary>
internal static class AutoPlanService
{
    /// <summary>
    /// De dagplanning-optimalisatie (#666): bepaalt per wedstrijd een planningsdoel, verwerkt ze in
    /// de vastgelegde rangorde, en laat de gedeelde <see cref="FieldScheduler"/> er slots bij
    /// zoeken. Postgres-vertaling van het SQL Server-origineel; zie
    /// <c>docs/ARCHITECTUUR-DATABASE-TIERS.md</c> §42.
    /// </summary>
    internal static async Task<AutoPlanResponse> AutoPlanAsync(
        string connectionString, AutoPlanRequest request, string clubCode, ILogger log)
    {
        bool isAllstars = clubCode.Equals("ALLSTARS", StringComparison.OrdinalIgnoreCase);
        int buffer = request.BufferMinuten ?? PlannerShared.StandardBufferMinutes;

        if (!DateOnly.TryParse(request.Datum, out var datum))
            return new AutoPlanResponse { Datum = request.Datum };

        var alleWedstrijden = await AllstarsTestDataRepository.GetAllMatchesForDatumAsync(connectionString, datum, clubCode);

        List<VeldInfo> velden;
        List<VeldBeschikbaarheidInfo> beschikbaarheid;
        if (isAllstars)
        {
            velden = await AllstarsTestDataRepository.GetAllstarsVeldenAsync(connectionString);
            beschikbaarheid = velden.Select(v => new VeldBeschikbaarheidInfo
            {
                VeldNummer = v.VeldNummer,
                BeschikbaarVanaf = new TimeOnly(8, 0),
                BeschikbaarTot = new TimeOnly(22, 0),
                GebruikZonsondergang = false
            }).ToList();
        }
        else
        {
            velden = await PlannerSettingsRepository.GetVeldenAsync(connectionString, clubCode);
            beschikbaarheid = await PlannerAvailabilityRepository.GetAvailableFieldsAsync(connectionString, datum, clubCode);
        }

        // Speeltijden per club, met terugval op de primaire club (#573/#666).
        var speeltijden = await GetSpeeltijdenMetTerugvalAsync(connectionString, clubCode);
        var optimalisatieAanvang = await PlannerSettingsRepository.GetOptimalisatieAanvangAsync(
            connectionString, clubCode);
        var veldInfoLookup = velden.ToDictionary(v => v.VeldNummer);
        int dagVanWeek = IsoDagVanWeek(datum);
        var voorkeurLookup = await PlannerSettingsRepository.GetVoorkeurTijdenLookupAsync(connectionString, dagVanWeek, clubCode);

        // TeamRegels expliciet op de opgevraagde club (#666) — géén terugval: leeg betekent
        // gewoon "dit team heeft geen regels".
        // #1960: teambuffers via dezelfde teamsleutel als voorkeursveld en voorkeurstijd.
        var teamBuffers = AutoPlanRegels.TeamBuffersVoorWedstrijden(alleWedstrijden.Select(w => w.TeamNaam),
            await TeamRulesRepository.GetAllTeamBuffersAsync(connectionString, clubCode), clubCode);
        var voorkeurVelden = await TeamRulesRepository.GetAllTeamVoorkeurVeldenAsync(connectionString, clubCode);

        // Paren i.p.v. een dictionary — zie de klasse-doc-comment over record-waardegelijkheid.
        var metDoel = alleWedstrijden
            .Select(w => (Wedstrijd: w, Doel: AutoPlanRegels.BepaalPlanDoel(
                w.TeamNaam, w.LeeftijdsCategorie, isAllstars, voorkeurVelden, voorkeurLookup,
                speeltijden, clubCode, optimalisatieAanvang)))
            .OrderBy(p => p.Doel.Laag)                 // regels vóór voorkeuren vóór defaults
            .ThenBy(p => p.Doel.Prioriteit)            // laag getal = belangrijker
            .ThenBy(p => p.Doel.DoelTijd.HasValue
                ? (int)p.Doel.DoelTijd!.Value.ToTimeSpan().TotalMinutes
                : AutoPlanRegels.GetDefaultTimeSortKey(p.Doel.Leeftijd.Length > 0 ? p.Doel.Leeftijd : null))
            .ThenBy(p => AutoPlanRegels.GetLeeftijdSortOrder(p.Doel.Leeftijd))
            .ThenBy(p => p.Wedstrijd.TeamNaam)
            .ToList();

        var scheduler = new FieldScheduler(beschikbaarheid, velden, buffer, teamBuffers);
        var items = PlanWedstrijden(metDoel, scheduler, speeltijden, veldInfoLookup, teamBuffers, buffer);

        VulTeamBuffers(items, teamBuffers);

        int zonderVeld = items.Count(i => !i.HeeftVeld);
        int zonderTijd = items.Count(i => !i.HeeftTijd);
        int teWijzigen = items.Count(i => i.Status is "nieuw-slot" or "wijziging");
        int nietInplanbaar = items.Count(i => i.Status == "niet-inplanbaar");

        var eindTijden = items
            .Where(i => i.OptimaalTijd != null && i.DuurMinuten > 0 && TimeOnly.TryParse(i.OptimaalTijd, out _))
            .Select(i => TimeOnly.Parse(i.OptimaalTijd!).AddMinutes(i.DuurMinuten)).ToList();
        string? eindTijd = eindTijden.Count > 0 ? eindTijden.Max().ToString("HH:mm") : null;

        var huidigeOccupations = items
            .Where(i => i.HeeftVeld && i.HeeftTijd && i.OptimaalVeldNummer.HasValue)
            .Select(i =>
            {
                var (huidigVeldNr, huidigeSubpositie) = VeldResolver.Resolve(i.HuidigeVeld,
                    velden.Select(v => ((string?)v.VeldNaam, v.VeldNummer)));
                if (huidigVeldNr == 0) return null;
                if (!TimeOnly.TryParse(i.HuidigeTijd, out var aTime)) return null;
                return new BestaandeWedstrijd
                {
                    Datum = datum, AanvangsTijd = aTime, EindTijd = aTime.AddMinutes(i.DuurMinuten),
                    VeldNummer = huidigVeldNr, VeldSubpositie = huidigeSubpositie, VeldDeelGebruik = i.Veldafmeting > 0 ? i.Veldafmeting : 1m,
                    LeeftijdsCategorie = i.LeeftijdsCategorie, TeamNaam = i.TeamNaam, Wedstrijd = i.Wedstrijd, Bron = "Sportlink"
                };
            }).Where(o => o != null).Cast<BestaandeWedstrijd>().ToList();

        var optimaleOccupations = items
            .Where(i => i.OptimaalVeldNummer.HasValue && i.OptimaalTijd != null && TimeOnly.TryParse(i.OptimaalTijd, out _))
            .Select(i => new BestaandeWedstrijd
            {
                Datum = datum, AanvangsTijd = TimeOnly.Parse(i.OptimaalTijd!),
                EindTijd = TimeOnly.Parse(i.OptimaalTijd!).AddMinutes(i.DuurMinuten),
                VeldNummer = i.OptimaalVeldNummer!.Value, VeldDeelGebruik = i.Veldafmeting > 0 ? i.Veldafmeting : 1m,
                VeldSubpositie = i.OptimaalVeld?.Contains(' ') == true ? i.OptimaalVeld.Split(' ').LastOrDefault() : null,
                LeeftijdsCategorie = i.LeeftijdsCategorie, TeamNaam = i.TeamNaam, Wedstrijd = i.Wedstrijd, Bron = "Optimaal"
            }).ToList();

        var htmlInstellingen = BouwHtmlInstellingen();
        string huidigeHtml = PlannerHtmlGenerator.GenereerHtml(datum, huidigeOccupations, new List<OptimalisatieSuggestie>(), velden, "huidig", htmlInstellingen);
        string optimaleHtml = PlannerHtmlGenerator.GenereerHtml(datum, optimaleOccupations, new List<OptimalisatieSuggestie>(), velden, "optimaal", htmlInstellingen);

        log.LogInformation("AutoPlan {Datum}: {Totaal} wedstrijden, {Wijzigen} te wijzigen, eindtijd {Eind}",
            datum, items.Count, teWijzigen, eindTijd ?? "?");

        return new AutoPlanResponse
        {
            Datum = request.Datum, TotaalWedstrijden = items.Count,
            ZonderVeld = zonderVeld, ZonderTijd = zonderTijd,
            TeWijzigen = teWijzigen, NietInplanbaar = nietInplanbaar,
            GeschatteEindTijd = eindTijd, Wedstrijden = items,
            HuidigeHtml = huidigeHtml, OptimaleHtml = optimaleHtml
        };
    }

    /// <summary>
    /// #1430: de ruwe teamregels in het contract zetten, zodat de handmatige conflictcontrole in de
    /// GUI na het verslepen dezelfde richtinggevoelige buffers toepast als de planner.
    /// </summary>
    private static void VulTeamBuffers(List<AutoPlanWedstrijdItem> items,
        Dictionary<string, (int bufferVoor, int bufferNa)> teamBuffers)
    {
        foreach (var item in items)
            (item.TeamBufferVoor, item.TeamBufferNa) = PlanningBufferRegels.TeamRegel(teamBuffers, item.TeamNaam);
    }

    /// <summary>
    /// Wijst elke wedstrijd in <paramref name="metDoel"/> (al gesorteerd op planningsrangorde) een
    /// slot toe via de gedeelde <see cref="FieldScheduler"/> — geëxtraheerd uit
    /// <see cref="AutoPlanAsync"/> als de meest zelfstandige sub-stap.
    /// </summary>
    internal static List<AutoPlanWedstrijdItem> PlanWedstrijden(
        List<(WedstrijdRaw Wedstrijd, PlanDoel Doel)> metDoel, FieldScheduler scheduler,
        Dictionary<string, Speeltijd> speeltijden, Dictionary<int, VeldInfo> veldInfoLookup,
        Dictionary<string, (int bufferVoor, int bufferNa)> teamBuffers, int buffer)
    {
        var items = new List<AutoPlanWedstrijdItem>();
        var veldNamen = veldInfoLookup.Values.Select(v => ((string?)v.VeldNaam, v.VeldNummer)).ToList();

        foreach (var (wedstrijd, doel) in metDoel)
        {
            var leeftijd = doel.Leeftijd;
            speeltijden.TryGetValue(leeftijd, out var speeltijdInfo);
            // WZ-ADR-014: de optimalisatie rekent alleen met de speeltijden van de club, nooit met
            // Sportlinks speelduur. Zonder speeltijdenrij is er geen duur: onbekend-team.
            if (speeltijdInfo == null)
            {
                items.Add(new AutoPlanWedstrijdItem
                {
                    WedstrijdCode = wedstrijd.WedstrijdCode,
                    Wedstrijd = wedstrijd.Wedstrijd,
                    TeamNaam = wedstrijd.TeamNaam,
                    LeeftijdsCategorie = string.IsNullOrWhiteSpace(leeftijd) ? null : leeftijd,
                    Competitiesoort = wedstrijd.Competitiesoort,
                    HuidigeVeld = wedstrijd.Veld,
                    HuidigeTijd = wedstrijd.AanvangsTijd,
                    HeeftVeld = !string.IsNullOrWhiteSpace(wedstrijd.Veld),
                    HeeftTijd = !string.IsNullOrWhiteSpace(wedstrijd.AanvangsTijd),
                    OptimaalVeld = wedstrijd.Veld,
                    OptimaalTijd = wedstrijd.AanvangsTijd,
                    Status = "onbekend-team",
                });
                continue;
            }

            // #1194: primair de subpositie die Sportlink per wedstrijd meegeeft (bijv. "veld 3 A"),
            // pas als Sportlink geen suffix meegeeft de teaminstelling — zie VeldafmetingVoorWedstrijd.
            // Stuurt zowel de scheduler hieronder als het gerapporteerde Veldafmeting-veld aan: vóór
            // deze fix blokkeerde een halve-veld-wedstrijd van een team met "heel veld" als default
            // (bijv. "V+1", dat vaak zelfs geen eigen speeltijden-rij heeft) onterecht het hele veld.
            var veldafmeting = VeldafmetingVoorWedstrijd(wedstrijd.Veld, veldNamen, speeltijdInfo?.Veldafmeting ?? 1.00m);

            IngeplandSlot? slot;
            string? voorkeurTijdStr = null;
            int? voorkeurAfwijking = null;
            int teamBufVoor = PlanningBufferRegels.Effectief(buffer,
                teamBuffers.TryGetValue(wedstrijd.TeamNaam, out var tb) ? tb.bufferVoor : null);
            // WZ-ADR-014: duur uit de speeltijden; paginabuffer en teamregels gelden voor elke wedstrijd.
            int duurMinuten = speeltijdInfo.WedstrijdTotaal;

            if (doel.DoelTijd.HasValue)
            {
                var doelTijd = doel.DoelTijd.Value;
                voorkeurTijdStr = doelTijd.ToString("HH:mm");
                slot = scheduler.FindAndOccupyNearTime(doelTijd, veldafmeting,
                    duurMinuten, teamBufVoor, wedstrijd.TeamNaam,
                    voorkeurVeldNummer: doel.VoorkeurVeldNummer, ondergrens: doel.OndergrensTijd);
                if (slot != null)
                    voorkeurAfwijking = (int)(slot.AanvangsTijd.ToTimeSpan() - doelTijd.ToTimeSpan()).TotalMinutes;
            }
            else
            {
                slot = doel.VoorkeurVeldNummer.HasValue
                    ? scheduler.FindAndOccupyNearTime(FieldScheduler.DagStart, veldafmeting,
                        duurMinuten, teamBufVoor, wedstrijd.TeamNaam,
                        voorkeurVeldNummer: doel.VoorkeurVeldNummer, ondergrens: doel.OndergrensTijd)
                    : scheduler.FindAndOccupyNextSlot(veldafmeting, duurMinuten,
                        teamBufVoor, wedstrijd.TeamNaam, doel.OndergrensTijd);
            }

            if (slot == null)
            {
                items.Add(new AutoPlanWedstrijdItem
                {
                    WedstrijdCode = wedstrijd.WedstrijdCode,
                    Wedstrijd = wedstrijd.Wedstrijd,
                    TeamNaam = wedstrijd.TeamNaam,
                    LeeftijdsCategorie = wedstrijd.LeeftijdsCategorie,
                    Competitiesoort = wedstrijd.Competitiesoort,
                    DuurMinuten = duurMinuten,
                    Veldafmeting = veldafmeting,
                    HuidigeVeld = wedstrijd.Veld,
                    HuidigeTijd = wedstrijd.AanvangsTijd,
                    HeeftVeld = !string.IsNullOrWhiteSpace(wedstrijd.Veld),
                    HeeftTijd = !string.IsNullOrWhiteSpace(wedstrijd.AanvangsTijd),
                    Status = "niet-inplanbaar",
                    NietInplanbaaarReden = "Geen beschikbaar veld gevonden voor deze datum"
                });
                continue;
            }

            var optimaalVeldNaam = veldInfoLookup.TryGetValue(slot.VeldNummer, out var vi) ? vi.VeldNaam : $"veld {slot.VeldNummer}";
            var optimaalVeld = AutoPlanRegels.BuildSportlinkVeldString(optimaalVeldNaam, slot.VeldSubpositie);
            var optimaalTijd = slot.AanvangsTijd.ToString("HH:mm");
            var huidigeVeldNorm = VeldNormalisatie.Normaliseer(wedstrijd.Veld);
            var optimaalVeldNorm = VeldNormalisatie.Normaliseer(optimaalVeld);
            bool heeftVeld = !string.IsNullOrWhiteSpace(wedstrijd.Veld);
            bool heeftTijd = !string.IsNullOrWhiteSpace(wedstrijd.AanvangsTijd);
            bool tijdWijzigt = wedstrijd.AanvangsTijd?.Trim() != optimaalTijd;
            bool veldWijzigt = huidigeVeldNorm != optimaalVeldNorm;
            string status = (!heeftVeld || !heeftTijd) ? "nieuw-slot" : (tijdWijzigt || veldWijzigt) ? "wijziging" : "ongewijzigd";

            items.Add(new AutoPlanWedstrijdItem
            {
                WedstrijdCode = wedstrijd.WedstrijdCode,
                Wedstrijd = wedstrijd.Wedstrijd,
                TeamNaam = wedstrijd.TeamNaam,
                LeeftijdsCategorie = string.IsNullOrWhiteSpace(leeftijd) ? null : leeftijd,
                Competitiesoort = wedstrijd.Competitiesoort,
                DuurMinuten = duurMinuten,
                Veldafmeting = veldafmeting,
                HuidigeVeld = wedstrijd.Veld,
                HuidigeTijd = wedstrijd.AanvangsTijd,
                HeeftVeld = heeftVeld,
                HeeftTijd = heeftTijd,
                OptimaalVeldNummer = slot.VeldNummer,
                OptimaalVeldNaam = optimaalVeldNaam,
                OptimaalVeld = optimaalVeld,
                OptimaalTijd = optimaalTijd,
                Status = status,
                VoorkeurTijd = voorkeurTijdStr,
                VoorkeurAfwijkingMinuten = voorkeurAfwijking,
                VoorkeurBron = doel.Bron,
                VoorkeurStatus = AutoPlanRegels.BepaalVoorkeurStatus(voorkeurTijdStr, voorkeurAfwijking),
                VoorkeurVeldNummer = doel.VoorkeurVeldNummer,
                VoorkeurVeldToegepast = doel.VoorkeurVeldNummer.HasValue
                    ? slot.VeldNummer == doel.VoorkeurVeldNummer.Value
                    : null
            });
        }

        return items;
    }

    /// <summary>
    /// Schrijft het AutoPlan-resultaat terug op de demowedstrijden. Uitsluitend in testmodus
    /// (ALLSTARS) — zelfde harde grens als het SQL Server-origineel: dit pad schrijft naar
    /// <c>his.matches</c> en mag nooit echte, gesynchroniseerde clubdata aanraken.
    /// </summary>
    internal static async Task<AutoPlanToepassenResponse> AutoPlanToepassenAsync(
        string connectionString, AutoPlanToepassenRequest request, string clubCode, ILogger log)
    {
        if (!clubCode.Equals("ALLSTARS", StringComparison.OrdinalIgnoreCase))
            throw new AutoPlanApplyForbiddenException();

        if (request.Toewijzingen != null)
            return await ApplyExactAsync(connectionString, request);

        var planResponse = await AutoPlanAsync(
            connectionString, new AutoPlanRequest { Datum = request.Datum, BufferMinuten = request.BufferMinuten }, clubCode, log);
        var response = new AutoPlanToepassenResponse();

        foreach (var item in planResponse.Wedstrijden)
        {
            if (item.Status is "ongewijzigd" or "niet-inplanbaar" or "onbekend-team") continue;
            if (item.WedstrijdCode == null) continue;
            if (item.OptimaalVeld == null || item.OptimaalTijd == null) continue;
            try
            {
                int updated = await AllstarsTestDataRepository.UpdateAllstarsMatchAsync(
                    connectionString, item.WedstrijdCode.Value, item.OptimaalVeld, item.OptimaalTijd);
                if (updated > 0) response.Bijgewerkt++;
                else { response.Mislukt++; response.Fouten.Add($"{item.Wedstrijd}: wedstrijdcode {item.WedstrijdCode} niet gevonden"); }
            }
            catch (Exception ex)
            {
                response.Mislukt++;
                log.LogError(ex, "AutoPlan: fout bij toepassen wedstrijd {Wedstrijd} ({Code})", item.Wedstrijd, item.WedstrijdCode);
                response.Fouten.Add($"{item.Wedstrijd}: technische fout bij toepassen — zie logs");
            }
        }
        log.LogInformation("AutoPlan toepassen {Datum}: {Bijgewerkt} bijgewerkt, {Mislukt} mislukt",
            LogWaarde.Schoon(request.Datum), response.Bijgewerkt, response.Mislukt);
        return response;
    }

    private static async Task<AutoPlanToepassenResponse> ApplyExactAsync(
        string connectionString, AutoPlanToepassenRequest request)
    {
        if (!DateOnly.TryParseExact(request.Datum, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var datum) || request.BufferMinuten is < 0 or > 480)
            throw new AutoPlanApplyConflictException();

        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var transaction = await conn.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var sources = await AllstarsTestDataRepository.GetAllMatchesForDatumAsync(conn, transaction, datum, "ALLSTARS");
            var velden = await AllstarsTestDataRepository.GetAllstarsVeldenAsync(conn, transaction);
            var speeltijden = await PlannerSettingsRepository.GetSpeeltijdenLookupAsync(conn, transaction, "ALLSTARS");
            if (speeltijden.Count == 0)
            {
                var primary = PostgresAppSettings.GetSetting("clubCode")
                    ?? throw new AutoPlanApplyConflictException();
                speeltijden = await PlannerSettingsRepository.GetSpeeltijdenLookupAsync(conn, transaction, primary);
            }
            var buffers = await TeamRulesRepository.GetAllTeamBuffersAsync(conn, transaction, "ALLSTARS");
            var choices = request.Toewijzingen!.Select(c => new AutoPlanApplyChoice(
                c.WedstrijdCode, c.HuidigeVeld, c.HuidigeTijd, c.VeldNummer, c.VeldSubpositie, c.Tijd)).ToList();
            var sourceRows = sources.Select(s => new AutoPlanApplySource(s.WedstrijdCode, s.Veld,
                s.AanvangsTijd, s.TeamNaam, s.LeeftijdsCategorie)).ToList();
            var writes = AutoPlanExactApply.Validate(choices, sourceRows, velden, speeltijden,
                buffers, request.BufferMinuten ?? PlannerShared.StandardBufferMinutes);
            var updated = await AutoPlanExactApply.PersistAsync(writes,
                write => AllstarsTestDataRepository.UpdateAllstarsMatchAsync(conn, transaction,
                    write.WedstrijdCode, write.VerwachtVeld, write.VerwachteTijd, write.Veld, write.Tijd),
                () => transaction.CommitAsync());
            return new AutoPlanToepassenResponse { Bijgewerkt = updated };
        }
        catch (PostgresException ex) when (AutoPlanApplyConflictException.IsTransactionConflict(ex.SqlState, null))
        {
            throw new AutoPlanApplyConflictException();
        }
    }

    /// <summary>
    /// De vier clubinstellingen voor de gedeelde HTML-generator (zie
    /// <c>docs/ARCHITECTUUR-DATABASE-TIERS.md</c> §42), uit de Postgres-cache.
    /// <para>
    /// <c>eersteElftalNaam</c> bestaat op geen van beide tiers als opgeslagen instelling — de
    /// generator valt daar zelf terug op <c>clubCode + " 1"</c>, precies zoals op de SQL
    /// Server-tier. Hier dus bewust <c>null</c> en geen verzonnen sleutel.
    /// </para>
    /// </summary>
    private static HtmlInstellingen BouwHtmlInstellingen() => new(
        Accommodatie: PostgresAppSettings.GetSetting("accommodatie") ?? "",
        PlannerAfzenderNaam: PostgresAppSettings.GetSetting("plannerAfzenderNaam")
            ?? throw new InvalidOperationException(
                "Vereiste instelling 'plannerafzendernaam' ontbreekt in public.appsettings"),
        EersteElftalNaam: null,
        ClubCode: PostgresAppSettings.GetSetting("clubCode"));

    internal static async Task<List<VeldbezettingItem>> VeldbezettingAsync(
        string connectionString, DateOnly datum, string clubCode)
    {
        bool isAllstars = clubCode.Equals("ALLSTARS", StringComparison.OrdinalIgnoreCase);
        var wedstrijden = await AllstarsTestDataRepository.GetAllMatchesForDatumAsync(connectionString, datum, clubCode);
        var speeltijden = await GetSpeeltijdenMetTerugvalAsync(connectionString, clubCode);
        var velden = isAllstars
            ? await AllstarsTestDataRepository.GetAllstarsVeldenAsync(connectionString)
            : await PlannerSettingsRepository.GetVeldenAsync(connectionString, clubCode);
        var veldNamen = velden.Select(v => ((string?)v.VeldNaam, v.VeldNummer)).ToList();

        return wedstrijden
            .Select(w =>
            {
                // #1863: O23 → JO23-speeltijd; dezelfde sleutel als de automatische planning.
                var leeftijd = AutoPlanRegels.SpeeltijdSleutelVoorWedstrijd(w.TeamNaam, w.LeeftijdsCategorie, isAllstars, speeltijden);
                speeltijden.TryGetValue(leeftijd, out var speeltijdInfo);

                return new VeldbezettingItem(
                    WedstrijdCode: w.WedstrijdCode,
                    Wedstrijd: w.Wedstrijd,
                    TeamNaam: w.TeamNaam,
                    Uitteam: w.Uitteam,
                    AanvangsTijd: w.AanvangsTijd,
                    Veld: w.Veld,
                    Competitiesoort: w.Competitiesoort,
                    LeeftijdsCategorie: w.LeeftijdsCategorie,
                    // #1547: Sportlinks eigen speelduur is leidend; speeltijden alleen als terugval.
                    DuurMinuten: VeldbezettingDuur.Bepaal(w.SportlinkSpeelduur, speeltijdInfo?.WedstrijdTotaal),
                    Veldafmeting: VeldafmetingVoorWedstrijd(w.Veld, veldNamen, speeltijdInfo?.Veldafmeting ?? 1.00m),
                    Tegenstander: SportlinkVeldbezettingSamenvoeging.Tegenstander(w.Wedstrijd, w.TeamNaam, w.Uitteam),
                    Wedstrijdnummer: w.Wedstrijdnummer,
                    PublicMatchId: w.PublicMatchId);
            })
            .OrderBy(w => string.IsNullOrWhiteSpace(w.AanvangsTijd) ? "99:99" : w.AanvangsTijd)
            .ToList();
    }

    /// <summary>
    /// Veldafmeting van één wedstrijd (#1194): primair de subpositie die Sportlink zelf in de
    /// <c>veld</c>-tekst meegeeft ("veld 3 A" → half veld), pas als Sportlink geen suffix meegeeft
    /// de <paramref name="terugvalVeldafmeting"/> uit <c>public.speeltijden</c> (de teaminstelling).
    /// <para>
    /// Vóór deze fix kwam <c>Veldafmeting</c> uitsluitend uit de teaminstelling — een team dat
    /// standaard een heel veld heeft maar ad-hoc een halve-veld-boeking krijgt (zoals "V+1", dat
    /// bovendien vaak helemaal geen <c>speeltijden</c>-rij heeft) werd dan altijd als heel veld
    /// behandeld: zowel in de Dagplanning-Gantt (balk te hoog, overlapt de volgende veldrij) als in
    /// de auto-plan-<see cref="FieldScheduler"/> (blokkeert onterecht het hele veld). Gebruikt
    /// dezelfde <see cref="global::Planner.Shared.VeldResolver"/> als de rest van de codebase — geen
    /// nieuwe, losstaande veld-tekst-parser.
    /// </para>
    /// </summary>
    private static decimal VeldafmetingVoorWedstrijd(
        string? ruweVeldTekst, IEnumerable<(string? VeldNaam, int VeldNummer)> velden, decimal terugvalVeldafmeting)
    {
        var (_, subpositie) = VeldResolver.Resolve(ruweVeldTekst, velden);
        return VeldResolver.SubpositieFractie(subpositie) ?? terugvalVeldafmeting;
    }

    private static async Task<Dictionary<string, Speeltijd>> GetSpeeltijdenMetTerugvalAsync(
        string connectionString, string clubCode)
    {
        var eigen = await PlannerSettingsRepository.GetSpeeltijdenLookupAsync(connectionString, clubCode);
        if (eigen.Count > 0) return eigen;

        var primair = PostgresAppSettings.GetSetting("clubCode")
            ?? throw new InvalidOperationException("Vereiste instelling 'clubCode' ontbreekt in public.appsettings");
        return await PlannerSettingsRepository.GetSpeeltijdenLookupAsync(connectionString, primair);
    }

    /// <summary>ISO-weekdag (1=maandag..7=zondag) — <see cref="DayOfWeek"/> telt zondag als 0.</summary>
    private static int IsoDagVanWeek(DateOnly datum) => (int)datum.DayOfWeek == 0 ? 7 : (int)datum.DayOfWeek;

}
