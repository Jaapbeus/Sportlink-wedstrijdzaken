using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

/// <summary>
/// Wat het teamrooster van één gewenste datum vindt (e-mailantwoord, #2032): de rij van het raster (bezet, vrij of
/// programma onbekend, met de KNVB-uitkomst) en wie beslist. <see cref="WieBeslist"/> is ook gevuld als de KNVB zelf
/// herplant; de rij heeft dan geen KNVB-uitkomst.
/// </summary>
public sealed record RoosterDatumBeoordeling(RoosterDag Dag, WieBeslist? WieBeslist)
{
    /// <summary>De KNVB plant de wedstrijd zelf opnieuw in: er is geen datum om te bevestigen.</summary>
    public bool KnvbPlantOpnieuw => WieBeslist == Knvb.WieBeslist.Knvb;

    /// <summary>
    /// Alleen een vrije dag waarvan de KNVB zegt dat de datum past en waarvoor de clubs onderling beslissen mag positief
    /// worden gepresenteerd. Een onbekend programma of een ontbrekend of onbekend KNVB-oordeel is nooit positief.
    /// </summary>
    public bool IsPositief => Dag.Status == DagStatus.Vrij
        && Dag.Knvb is { Oordeel: DatumOordeel.Past, WieBeslist: Knvb.WieBeslist.ClubsOnderling };

    /// <summary>Het KNVB-categorieveld van het team is leeg (geldt als B, standaard).</summary>
    public bool CategorieIsStandaard { get; init; }
    public bool KalenderRegioOntbreekt { get; init; }

    /// <summary>De veldbezetting van de club is voor deze datum nog voorlopig: geen of verouderde dekking, of de datum ligt na de clubhorizon (zoals <see cref="VeldOordeel.Voorlopig"/> in het raster).</summary>
    public bool ClubVeldVoorlopig { get; init; }

    /// <summary>
    /// Waarom een anders positieve datum toch niet bevestigd mag worden, anders <c>null</c>. Rechtstreeks verzenden met een
    /// leeg categorieveld (ook uit: de categorie bepaalt de KNVB-regels) en, voor een thuiswedstrijd, een voorlopige clubveldbezetting.
    /// In reviewmodus blijft de standaardcategorie acceptabel.
    /// </summary>
    public string? NietBevestigdReden(bool rechtstreeksVerzenden, bool uit)
    {
        if (!IsPositief)
            return null;
        if (rechtstreeksVerzenden && CategorieIsStandaard)
            return "De KNVB-categorie van het team is nog niet ingesteld.";
        if (rechtstreeksVerzenden && KalenderRegioOntbreekt)
            return "De KNVB-kalenderregio van het team is nog onbekend.";
        if (!uit && ClubVeldVoorlopig)
            return "De veldbezetting van de club is voor deze datum nog voorlopig.";
        return null;
    }
}
