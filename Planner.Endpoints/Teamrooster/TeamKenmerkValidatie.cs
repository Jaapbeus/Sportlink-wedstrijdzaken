namespace Planner.Endpoints.Teamrooster;

/// <summary>Validatie van de categorie-invoer van <c>PUT api/beheer/teams/{teamId}/categorie</c> (#2032).</summary>
public static class TeamKenmerkValidatie
{
    public const string FoutMelding = "Ongeldige categorie: kies A, B of laat leeg (telt als B).";

    /// <summary>
    /// "A" of "B" (hoofdlettergevoelig, getrimd) geeft die waarde; null of leeg geeft null (niet ingesteld).
    /// Alles anders is ongeldig, met een Nederlandse melding.
    /// </summary>
    public static bool TryNormaliseerCategorie(string? invoer, out string? categorie, out string? fout)
    {
        categorie = null;
        fout = null;
        var waarde = invoer?.Trim();
        if (string.IsNullOrEmpty(waarde))
            return true;
        if (waarde is "A" or "B")
        {
            categorie = waarde;
            return true;
        }

        fout = FoutMelding;
        return false;
    }
}
