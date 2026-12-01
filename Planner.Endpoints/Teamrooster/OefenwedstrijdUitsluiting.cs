using Planner.Shared;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>
/// Herkent in de bezetting van een dag de eigen oefenwedstrijd die de beschikbaarheidscheck van het teamrooster
/// buiten beschouwing moet laten (#2032): met een wedstrijdcode op die code; zonder code (zelf geplande
/// oefenwedstrijd) op datum, veld, aanvangstijd en wedstrijdnaam. Tier-onafhankelijk: de tiers leveren alleen de
/// <see cref="BestaandeWedstrijd"/>-rijen en de velden.
/// </summary>
public static class OefenwedstrijdUitsluiting
{
    /// <summary>Is <paramref name="bezetting"/> de uit te sluiten oefenwedstrijd <paramref name="uitTeSluiten"/>?</summary>
    public static bool IsDezeWedstrijd(
        BestaandeWedstrijd bezetting, RoosterWedstrijd uitTeSluiten, IReadOnlyList<VeldInfo> velden)
    {
        if (uitTeSluiten.Wedstrijdcode is { } code)
            return bezetting.Wedstrijdcode == code;

        if (uitTeSluiten.Aanvang is not { } aanvang || uitTeSluiten.Veld is null || uitTeSluiten.Omschrijving is null)
            return false;

        var veld = velden.FirstOrDefault(v => string.Equals(v.VeldNaam, uitTeSluiten.Veld, StringComparison.OrdinalIgnoreCase));
        return veld is not null
            && bezetting.Datum == uitTeSluiten.Datum
            && bezetting.VeldNummer == veld.VeldNummer
            && bezetting.AanvangsTijd == aanvang
            && string.Equals(bezetting.Wedstrijd?.Trim(), uitTeSluiten.Omschrijving.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>De bezetting zonder de uit te sluiten oefenwedstrijd; zonder uitsluiting is het de lijst zelf.</summary>
    public static List<BestaandeWedstrijd> Filter(
        List<BestaandeWedstrijd> bezetting, RoosterWedstrijd? uitTeSluiten, IReadOnlyList<VeldInfo> velden)
        => uitTeSluiten is null ? bezetting : bezetting.Where(b => !IsDezeWedstrijd(b, uitTeSluiten, velden)).ToList();
}
