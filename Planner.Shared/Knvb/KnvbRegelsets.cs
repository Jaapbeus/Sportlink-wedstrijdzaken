namespace Planner.Shared.Knvb;

/// <summary>Zoekt de verplaatsingsregels van een seizoen. Alleen 2026/2027 bestaat; elk ander seizoen geeft null.</summary>
public static class KnvbRegelsets
{
    private static readonly KnvbRegelset2026_2027 Regelset2026 = new();

    public static IKnvbRegelset? VoorSeizoen(string seizoen)
        => seizoen == Regelset2026.Seizoen ? Regelset2026 : null;
}
