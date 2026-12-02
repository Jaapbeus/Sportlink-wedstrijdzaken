using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>Een veldantwoord met vaste inhoud, zoals de bestaande beschikbaarheidscheck het teruggeeft.</summary>
internal sealed class FakeAntwoord : IAntwoordBeschikbaarheid
{
    public bool Beschikbaar { get; set; }
    public SlotToewijzing? Toewijzing { get; set; }
    public bool HeeftTeamConflict { get; set; }
    public string? Reden { get; set; }
    public string? GecontroleerdDagdeel { get; set; }
    public List<SlotToewijzing> Alternatieven { get; set; } = [];
    public IReadOnlyList<IAntwoordVenster>? BeschikbareVensters { get; set; }
    public List<string> Waarschuwingen { get; set; } = [];

    public static FakeAntwoord MetSlot(string tijd = "10:00") =>
        new() { Beschikbaar = true, Toewijzing = new SlotToewijzing { AanvangsTijd = tijd, VeldNaam = "Veld 1" } };

    public static FakeAntwoord Vol() => new() { Beschikbaar = false, Reden = "Alle velden zijn bezet." };

    public static FakeAntwoord LaterSlot(string tijd) =>
        new() { Beschikbaar = false, Alternatieven = [new SlotToewijzing { AanvangsTijd = tijd, VeldNaam = "Veld 2" }] };
}

/// <summary>Poort met vaste gegevens die elke aanroep onthoudt.</summary>
internal sealed class FakeTeamRoosterPoort : ITeamRoosterPoort
{
    public RoosterTeam? Team { get; set; } = new(7, "ALLSTARS 1", "Senioren", null);
    public List<SeizoenPeriode> Seizoenen { get; set; } = [TeamRoosterTestData.Seizoen];
    public List<RoosterWedstrijd> Wedstrijden { get; set; } = [];
    public List<DekkingJob> Jobs { get; set; } = [TeamRoosterTestData.AllesGedekt()];
    public Func<string, string, string, SpoorKalender?> Kalender { get; set; } = (_, _, spoor) => TeamRoosterTestData.Kalender(spoor);
    public RoosterClubInstellingen Instellingen { get; set; } = new(DayOfWeek.Saturday, false, "West");
    public bool SnipperdagGebruikt { get; set; }
    public int? Speelschema { get; set; }
    public List<string> TeamSpeeldagen { get; set; } = [];
    public DateOnly? Horizon { get; set; } = TeamRoosterTestData.Seizoen.TotEnMet;
    public int HorizonVragen { get; private set; }
    public Func<VeldControleVraag, IAntwoordBeschikbaarheid> Veld { get; set; } = _ => FakeAntwoord.MetSlot();

    public List<string> Aanroepen { get; } = [];
    public List<VeldControleVraag> VeldVragen { get; } = [];
    public List<(string Seizoen, string Regio, string Spoor)> KalenderVragen { get; } = [];
    public List<DateTimeOffset> JobVragen { get; } = [];

    public Task<RoosterTeam?> ZoekTeamAsync(int? teamId, string? teamNaam)
    {
        Aanroepen.Add(nameof(ZoekTeamAsync));
        return Task.FromResult(Team);
    }

    public Task<IReadOnlyList<SeizoenPeriode>> HaalSeizoenenOpAsync()
    {
        Aanroepen.Add(nameof(HaalSeizoenenOpAsync));
        return Task.FromResult<IReadOnlyList<SeizoenPeriode>>(Seizoenen);
    }

    public Task<IReadOnlyList<RoosterWedstrijd>> HaalWedstrijdenOpAsync(RoosterTeam team, DateOnly van, DateOnly totEnMet)
    {
        Aanroepen.Add(nameof(HaalWedstrijdenOpAsync));
        return Task.FromResult<IReadOnlyList<RoosterWedstrijd>>(Wedstrijden.Where(w => w.Datum >= van && w.Datum <= totEnMet).ToList());
    }

    public Task<IReadOnlyList<DekkingJob>> HaalDekkingJobsOpAsync(DateTimeOffset afgerondVanafUtc)
    {
        Aanroepen.Add(nameof(HaalDekkingJobsOpAsync));
        JobVragen.Add(afgerondVanafUtc);
        return Task.FromResult<IReadOnlyList<DekkingJob>>(Jobs);
    }

    public Task<SpoorKalender?> HaalKalenderOpAsync(string seizoen, string regio, string spoor)
    {
        Aanroepen.Add(nameof(HaalKalenderOpAsync));
        KalenderVragen.Add((seizoen, regio, spoor));
        return Task.FromResult(Kalender(seizoen, regio, spoor));
    }

    public Func<int, string, string?> TeamRegio { get; set; } = (_, _) => null;

    public Func<int, string, TeamKenmerkDto?>? TeamKenmerk { get; set; }
    public Task<TeamKenmerkDto?> HaalTeamKenmerkOpAsync(int teamId, string seizoen)
    {
        var regio = TeamRegio(teamId, seizoen);
        return Task.FromResult(TeamKenmerk is not null ? TeamKenmerk(teamId, seizoen) : new TeamKenmerkDto
        {
            Categorie = Team?.HandmatigeCategorie, KalenderRegio = regio,
            RegioKeuze = regio is null ? "clubstandaard" : "handmatig"
        });
    }

    public Task<string?> HaalTeamRegioOpAsync(int teamId, string seizoen) => Task.FromResult(TeamRegio(teamId, seizoen));

    public Task<RoosterClubInstellingen> HaalClubInstellingenOpAsync() => Task.FromResult(Instellingen);

    public Task<int?> HaalSpeelschemaOpAsync(RoosterTeam team, long? pouleCode = null)
    {
        Aanroepen.Add(nameof(HaalSpeelschemaOpAsync));
        return Task.FromResult(Speelschema);
    }

    public Task<IReadOnlyList<string>> HaalTeamSpeeldagenOpAsync(RoosterTeam team)
        => Task.FromResult<IReadOnlyList<string>>(TeamSpeeldagen);

    public Task<bool> IsSnipperdagGebruiktAsync(int teamId, string seizoen) => Task.FromResult(SnipperdagGebruikt);

    public Task<DateOnly?> HaalClubProgrammaHorizonAsync()
    {
        HorizonVragen++;
        return Task.FromResult(Horizon);
    }

    public Task<IAntwoordBeschikbaarheid> ControleerVeldAsync(VeldControleVraag vraag)
    {
        Aanroepen.Add(nameof(ControleerVeldAsync));
        VeldVragen.Add(vraag);
        return Task.FromResult(Veld(vraag));
    }
}

/// <summary>Vaste gegevens: seizoen 2026/2027, senioren, spoor senioren-b, vandaag maandag 2026-11-30.</summary>
internal static class TeamRoosterTestData
{
    public static readonly DateOnly Vandaag = new(2026, 11, 30);
    public static readonly DateTimeOffset Nu = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    public static readonly SeizoenPeriode Seizoen = new("2026/2027", new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30));
    public static readonly DateOnly Gekozen = new(2026, 12, 5);
    public const long GekozenCode = 100;

    public static DateOnly D(string datum) => DateOnly.Parse(datum, System.Globalization.CultureInfo.InvariantCulture);

    public static DekkingJob AllesGedekt() => new(Seizoen.Van, Seizoen.TotEnMet, true, Nu.AddHours(-2));

    public static RoosterWedstrijd Wedstrijd(
        DateOnly datum, long? code, WedstrijdSoort soort = WedstrijdSoort.Competitie, ThuisUit thuisUit = ThuisUit.Thuis,
        WedstrijdStatus status = WedstrijdStatus.Gepland, string? competitie = "Mannen Zaterdag", string? klasse = "3e klasse",
        bool zelfGepland = false) =>
        new(code, datum, new TimeOnly(10, 0), thuisUit, "ALLSTARS 2", soort, status, competitie, klasse, null, null, null, null, zelfGepland);

    /// <summary>Zaterdagen 19 sep 2026 t/m 29 mei 2027; winterstop 19 dec t/m 9 jan is KNVB-vrij.</summary>
    public static SpoorKalender Kalender(string spoor, KalenderStatus status = KalenderStatus.Gecontroleerd)
    {
        var dagen = new List<SpoorDag>();
        for (var d = D("2026-09-19"); d <= D("2027-05-29"); d = d.AddDays(7))
        {
            var vrij = d >= D("2026-12-19") && d <= D("2027-01-09");
            dagen.Add(new SpoorDag(d, vrij ? KalenderDagtype.Vrij : KalenderDagtype.Competitie, null));
        }
        return new SpoorKalender("2026/2027", "West", spoor, status, D("2026-09-19"), "test", dagen);
    }

    /// <summary>Gekozen wedstrijd op 5 dec; 12 dec en 16 jan bezet; daarna vrije speeldagen.</summary>
    public static List<RoosterWedstrijd> Programma() =>
    [
        Wedstrijd(D("2026-11-21"), 99, status: WedstrijdStatus.Gespeeld),
        Wedstrijd(Gekozen, GekozenCode),
        Wedstrijd(D("2026-12-12"), 101),
        Wedstrijd(D("2027-01-16"), 102, thuisUit: ThuisUit.Uit),
    ];

    public static TeamRoosterVraag Vraag(long? code = GekozenCode, DateOnly? vanaf = null, int aantal = 8) =>
        new(7, null, code, vanaf, aantal);
}
