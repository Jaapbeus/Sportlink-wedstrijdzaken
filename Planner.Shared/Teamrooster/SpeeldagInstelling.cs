namespace Planner.Shared.Teamrooster;

/// <summary>De clubinstelling speeldag (#2032): "zaterdag" of "zondag", en niets anders.</summary>
public static class SpeeldagInstelling
{
    public const string Zaterdag = "zaterdag";
    public const string Zondag = "zondag";

    /// <summary>Alleen de exacte waarden "zaterdag" en "zondag" (de kolom heeft een check-constraint).</summary>
    public static bool IsGeldig(string? tekst) => tekst is Zaterdag or Zondag;

    /// <summary>De weekdag bij de instelling; null als de tekst niet geldig is.</summary>
    public static DayOfWeek? NaarDag(string? tekst) => tekst switch
    {
        Zaterdag => DayOfWeek.Saturday,
        Zondag => DayOfWeek.Sunday,
        _ => null,
    };

    /// <summary>De instellingstekst bij een weekdag; alleen zaterdag en zondag bestaan.</summary>
    public static string NaarTekst(DayOfWeek dag) => dag switch
    {
        DayOfWeek.Saturday => Zaterdag,
        DayOfWeek.Sunday => Zondag,
        _ => throw new ArgumentOutOfRangeException(nameof(dag), dag, "Alleen zaterdag en zondag zijn speeldagen."),
    };
}
