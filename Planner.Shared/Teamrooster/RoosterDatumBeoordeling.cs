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
}
