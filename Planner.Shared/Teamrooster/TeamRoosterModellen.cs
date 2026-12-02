using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

// Contracttypen voor het teamrooster (#2032): een vooranalyse vóór de bestaande beschikbaarheidscheck.
// De kern bepaalt per speeldag eerst de bezetting, dan of de dag aantoonbaar vrij is, en pas daarna
// komen veld (uitkomst van de bestaande check, door de tier aangeleverd) en KNVB-regels. Pure gegevens;
// de tiers leveren alleen invoer.

public enum ThuisUit { Thuis, Uit }

public enum WedstrijdSoort { Competitie, Beker, Oefenwedstrijd }

public enum WedstrijdStatus { Gepland, Afgelast, Gestaakt, Gespeeld }

/// <summary>
/// Eén wedstrijd van het team uit de Sportlink-kopie, of een zelf geplande oefenwedstrijd
/// (<paramref name="ZelfGepland"/>, dan zonder wedstrijdcode). Een afgelaste wedstrijd houdt in Sportlink
/// zijn oorspronkelijke datum tot hij verplaatst is; status Afgelast betekent dus "nog geen nieuwe datum".
/// </summary>
public sealed record RoosterWedstrijd(
    long? Wedstrijdcode, DateOnly Datum, TimeOnly? Aanvang, ThuisUit ThuisUit, string Tegenstander,
    WedstrijdSoort Soort, WedstrijdStatus Status, string? Competitie, string? Klasse, string? Poule,
    string? Veld, string? Accommodatie, string? Omschrijving, bool ZelfGepland)
{
    public long? PouleCode { get; init; }
}

/// <summary>Een seizoen van de club; <paramref name="Naam"/> in de vorm "2026/2027".</summary>
public sealed record SeizoenPeriode(string Naam, DateOnly Van, DateOnly TotEnMet);

/// <summary>
/// Eén afgeronde synchronisatiejob: het datumbereik dat hij heeft opgehaald en of hij volledig slaagde.
/// Een deels mislukte of afgekapte job is niet geslaagd en dekt geen enkele datum uit zijn bereik.
/// </summary>
public sealed record DekkingJob(DateOnly BereikVan, DateOnly BereikTotEnMet, bool Geslaagd, DateTimeOffset AfgerondOpUtc);

public sealed record DekkingUitkomst(bool Gedekt, DateTimeOffset? BijgewerktOpUtc, string? Reden);

/// <summary>Fase uit de competitienaam in Sportlink; beide null = hele-seizoencompetitie.</summary>
public sealed record CompetitieFase(int? Fase, string? Reeks)
{
    public bool HeeftFase => Fase.HasValue;
}

public enum DagStatus { Bezet, Vrij, ProgrammaOnbekend }

public enum VeldOordeel { NietGecontroleerd, Slot, Vol, Voorlopig, Uitwedstrijd }

public sealed record VeldSlot(string VeldNaam, TimeOnly Aanvang, bool AfwijkendVanGebruikelijk);

/// <summary>
/// Uitkomst van de bestaande beschikbaarheidscheck voor één vrije thuisdag.
/// <paramref name="MogelijkAlsOefenwedstrijdWijkt"/>: het slot bestaat alleen als de oefenwedstrijd van
/// het team op die dag wijkt.
/// </summary>
public sealed record VeldUitkomst(VeldOordeel Oordeel, VeldSlot? Slot, bool MogelijkAlsOefenwedstrijdWijkt, string? Reden);

/// <summary>Eén rij van het raster.</summary>
public sealed record RoosterDag(
    DateOnly Datum, bool Doordeweeks, DagStatus Status, string? StatusReden,
    IReadOnlyList<RoosterWedstrijd> Wedstrijden, RoosterWedstrijd? Oefenwedstrijd, int? Fase,
    VeldUitkomst? Veld, KnvbUitkomst? Knvb, bool Voorstelbaar, string? NietVoorstelbaarReden, int? Rang);

/// <summary>Alle invoer voor de kern. De tier vult dit uit de database; de kern rekent zonder database.</summary>
public sealed record TeamRoosterInvoer
{
    public required string Team { get; init; }
    public int? TeamId { get; init; }

    /// <summary>Alle wedstrijden van het team in het seizoen, alle statussen, ook uit het verleden.</summary>
    public required IReadOnlyList<RoosterWedstrijd> Wedstrijden { get; init; }

    public required SeizoenPeriode Seizoen { get; init; }
    public DayOfWeek Speeldag { get; init; } = DayOfWeek.Saturday;

    /// <summary>Waar de categorie vandaan komt (handmatig, Sportlink of standaard B).</summary>
    public CategorieBron CategorieBron { get; init; } = CategorieBron.Standaard;

    /// <summary>Hint: Sportlink meldt "A-cat" terwijl de categorie niet handmatig is ingesteld (verandert de beoordeling niet).</summary>
    public bool SportlinkMeldtCategorieA { get; init; }

    /// <summary>Nederlandse kalenderdatum van vandaag.</summary>
    public required DateOnly Vandaag { get; init; }
    public required DateTimeOffset NuUtc { get; init; }

    public IReadOnlyList<DekkingJob> Jobs { get; init; } = [];
    public TimeSpan MaxDekkingsLeeftijd { get; init; } = TimeSpan.FromHours(48);

    public SpoorKalender? Kalender { get; init; }

    /// <summary>
    /// Waar als <see cref="Kalender"/> een conceptkalender is die voor de voorstellen in reviewmodus als gecontroleerd is
    /// behandeld (#2045); het resultaat meldt dan nog steeds status <c>concept</c>.
    /// </summary>
    public bool ConceptKalenderGebruikt { get; init; }
    public IReadOnlyList<ProgrammaPeriode> Perioden { get; init; } = [];
    public IKnvbRegelset? Regelset { get; init; }

    public TeamCategorie Categorie { get; init; } = TeamCategorie.B;
    public bool CategorieIsStandaard { get; init; } = true;
    public string? LeeftijdsCategorie { get; init; }
    public string? Spoor { get; init; }
    public string? Regio { get; init; }

    /// <summary>De wedstrijd waarvoor een nieuwe datum wordt gezocht; null = alleen bezetting tonen.</summary>
    public long? GekozenWedstrijdcode { get; init; }
    public CompetitieFase? GekozenIndeling { get; init; }
    public string? GekozenCompetitie { get; init; }
    public string? GekozenKlasse { get; init; }

    /// <summary>Uitkomsten van de bestaande beschikbaarheidscheck, per datum, door de tier aangeleverd.</summary>
    public IReadOnlyDictionary<DateOnly, VeldUitkomst> VeldUitkomsten { get; init; } = new Dictionary<DateOnly, VeldUitkomst>();

    public bool DoordeweeksToegestaan { get; init; }
    public bool SnipperdagGebruikt { get; init; }
}

/// <summary>Het raster met kopgegevens. Wat niet voorstelbaar is blijft zichtbaar, met de reden.</summary>
public sealed record TeamRoosterResultaat
{
    public required string Team { get; init; }
    public int? TeamId { get; init; }
    public required SeizoenPeriode Seizoen { get; init; }
    public DayOfWeek Speeldag { get; init; }
    public TeamCategorie Categorie { get; init; }
    public bool CategorieIsStandaard { get; init; }
    public CategorieBron CategorieBron { get; init; } = CategorieBron.Standaard;
    public bool SportlinkMeldtCategorieA { get; init; }
    public string? Spoor { get; init; }
    public string? Regio { get; init; }
    public KalenderStatus KalenderStatus { get; init; }

    /// <summary>De voorstellen zijn gebaseerd op een conceptkalender die nog niet is gecontroleerd (#2045, alleen reviewmodus).</summary>
    public bool ConceptKalenderGebruikt { get; init; }

    public RoosterWedstrijd? GekozenWedstrijd { get; init; }
    public Situatie? Situatie { get; init; }
    public CompetitieFase? Fase { get; init; }
    public WieBeslist? WieBeslist { get; init; }

    /// <summary>Kopmelding in gewone taal, bijvoorbeeld "De KNVB plant deze wedstrijd opnieuw in".</summary>
    public string? Melding { get; init; }

    public SnipperdagUitkomst? Snipperdag { get; init; }
    public string? AanvangstijdAanwijzing { get; init; }
    public DateTimeOffset? DekkingBijgewerktOpUtc { get; init; }

    public required IReadOnlyList<RoosterDag> Dagen { get; init; }
    public IReadOnlyList<RoosterWedstrijd> AfgelastZonderNieuweDatum { get; init; } = [];
    public IReadOnlyList<RoosterWedstrijd> Gestaakt { get; init; } = [];

    /// <summary>
    /// Alle wedstrijden die als te verzetten wedstrijd gekozen kunnen worden: geplande wedstrijden na vandaag op elke weekdag
    /// en alle afgelaste wedstrijden, zonder zelf geplande oefenwedstrijden zonder code, op datum gesorteerd.
    /// </summary>
    public IReadOnlyList<RoosterWedstrijd> KiesbareWedstrijden { get; init; } = [];

    /// <summary>Vrije thuisdagen waarvoor de tier nog geen velduitkomst heeft aangeleverd, in rastervolgorde.</summary>
    public IReadOnlyList<DateOnly> VeldNogTeControleren { get; init; } = [];
}

/// <summary>Aanwijzingen uit een e-mail om de bedoelde wedstrijd vast te stellen.</summary>
public sealed record WedstrijdAanwijzing(DateOnly? Datum, string? Tegenstander);

public enum BepalingUitkomst { Een, Meerdere, Geen }

public sealed record WedstrijdBepalingResultaat(
    BepalingUitkomst Uitkomst, RoosterWedstrijd? Wedstrijd, IReadOnlyList<RoosterWedstrijd> Kandidaten);
