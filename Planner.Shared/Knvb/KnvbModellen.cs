using Planner.Shared.Teamrooster;

namespace Planner.Shared.Knvb;

// Contracttypen voor de KNVB-kant van het teamrooster (#2032): kalender per spoor, verplaatsingsregels
// per seizoen en de uitkomst per kandidaatdatum. Pure gegevens, geen databasetoegang. De regels zelf
// staan in de regelset per seizoen; ontbreekt kalender, spoor of regel, dan is het oordeel Onbekend
// en wordt er nooit geraden.

/// <summary>KNVB-verplaatsingscategorie van een team. Een leeg veld in de database telt als B.</summary>
public enum TeamCategorie { A, B }

/// <summary>Herkomst van de effectieve categorie. Standaard B duidt op ontbrekend bewijs.</summary>
public enum CategorieBron { Standaard, Handmatig, Sportlink, Knvb }

/// <summary>Wat voor dag een datum is voor één spoor van de speeldagenkalender.</summary>
public enum KalenderDagtype { Competitie, Beker, Inhaal, InhaalOfBeker, Vrij, Nacompetitie }

/// <summary>
/// Hoe betrouwbaar de kalender van één seizoen + regio + spoor is. Alleen <see cref="Gecontroleerd"/>
/// mag tot een KNVB-oordeel leiden; <see cref="Concept"/> is overgenomen maar nog niet nagekeken.
/// </summary>
public enum KalenderStatus { Ontbreekt, AlleenStartdatum, Concept, Gecontroleerd }

/// <summary>Eén datum van een spoor. <paramref name="Fase"/> is alleen gevuld bij fasevoetbal.</summary>
public sealed record SpoorDag(DateOnly Datum, KalenderDagtype Dagtype, int? Fase);

/// <summary>De kalender van één seizoen + regio + spoor, met versie en status.</summary>
public sealed record SpoorKalender(
    string Seizoen, string Regio, string Spoor, KalenderStatus Status,
    DateOnly? Startdatum, string? Bronversie, IReadOnlyList<SpoorDag> Dagen)
{
    public bool IsGecontroleerd => Status == KalenderStatus.Gecontroleerd;
}

/// <summary>
/// Een programmaperiode van een spoor: een fase, of bij een hele-seizoencompetitie het seizoen
/// (<paramref name="Fase"/> = null). <paramref name="TotEnMet"/> is de dag vóór de start van de volgende
/// periode, zodat het inhaalweekend na een fase bij die fase hoort.
/// <paramref name="EersteInhaalNaFase"/> is de eerste inhaaldatum na de laatste speeldag van de fase.
/// </summary>
public sealed record ProgrammaPeriode(int? Fase, DateOnly Van, DateOnly TotEnMet, DateOnly? EersteInhaalNaFase);

/// <summary>Verplaatsen = de wedstrijd staat nog gepland; inhalen = de wedstrijd is afgelast.</summary>
public enum Situatie { Verplaatsen, Inhalen }

public enum DatumOordeel { Past, PastNiet, Onbekend }

public enum WieBeslist { ClubsOnderling, Knvb, Onbekend }

[Flags]
public enum AkkoordNodig
{
    Geen = 0,
    Tegenstander = 1,
    Knvb = 2,
    ThuisclubVeldEnTijd = 4,
    MeldenBijKnvb = 8
}

/// <summary>
/// KNVB-uitkomst voor één kandidaatdatum: past de datum, wie beslist en welk akkoord is nodig.
/// <paramref name="Reden"/> is gewone taal en past ook in een e-mailantwoord.
/// </summary>
public sealed record KnvbUitkomst(
    DatumOordeel Oordeel, WieBeslist WieBeslist, AkkoordNodig Akkoord,
    DateOnly? UitersteDatum, string Reden, bool IsInhaaldag);

/// <summary>Alles wat de regelset over de gekozen wedstrijd moet weten.</summary>
public sealed record KnvbWedstrijdContext(
    Situatie Situatie, WedstrijdSoort Soort, DateOnly OorspronkelijkeDatum, ThuisUit ThuisUit,
    TeamCategorie Categorie, bool CategorieIsStandaard, string? LeeftijdsCategorie,
    string? Competitie, string? Klasse, string? Spoor, int? Fase,
    string Seizoen, DateOnly SeizoenEinde, DayOfWeek Speeldag);

/// <summary>Snipperdagmelding voor de gekozen wedstrijd. Alleen een melding: de app vraagt niets aan.</summary>
public sealed record SnipperdagUitkomst(
    bool InAanmerking, bool Gebruikt, DateOnly? SeizoensGrens, DateTime? AanvraagDeadline, string Melding);

/// <summary>
/// De verplaatsingsregels van één seizoen. Implementaties zijn pure gegevens + toetsing en leggen per
/// regel de bron vast. Spreken twee bronnen elkaar tegen voor een datum, dan is het oordeel Onbekend.
/// </summary>
public interface IKnvbRegelset
{
    /// <summary>Seizoen in de vorm "2026/2027".</summary>
    string Seizoen { get; }

    /// <summary>Document(en) en publicatiedatum waarop de regels zijn gebaseerd.</summary>
    string Bronversie { get; }

    /// <summary>Wie de nieuwe datum bepaalt voor deze wedstrijd en situatie.</summary>
    WieBeslist WieBeslist(KnvbWedstrijdContext context);

    /// <summary>Beoordeelt één kandidaatdatum voor de gekozen wedstrijd.</summary>
    KnvbUitkomst Beoordeel(
        KnvbWedstrijdContext context, DateOnly kandidaat, SpoorKalender? kalender,
        IReadOnlyList<ProgrammaPeriode> perioden, DateOnly vandaag);

    /// <summary>Snipperdagmelding voor de gekozen wedstrijd.</summary>
    SnipperdagUitkomst Snipperdag(KnvbWedstrijdContext context, bool gebruikt);

    /// <summary>Aanwijzing over alleen de aanvangstijd wijzigen, of null als die niet van toepassing is.</summary>
    string? AanvangstijdAanwijzing(KnvbWedstrijdContext context, DateOnly vandaag);
}
