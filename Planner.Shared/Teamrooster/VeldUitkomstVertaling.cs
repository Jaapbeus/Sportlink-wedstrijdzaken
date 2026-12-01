using System.Globalization;
using Planner.Shared.Email;

namespace Planner.Shared.Teamrooster;

/// <summary>
/// Vertaalt het antwoord van de bestaande beschikbaarheidscheck naar een <see cref="VeldUitkomst"/> (#2032).
/// De check blijft de enige plek waar veld en tijd worden berekend.
/// </summary>
public static class VeldUitkomstVertaling
{
    public static VeldUitkomst Uit(
        IAntwoordBeschikbaarheid antwoord, TimeOnly? gebruikelijkeAanvang, bool oefenwedstrijdUitgesloten, bool clubGedekt)
    {
        var toewijzing = antwoord.Toewijzing ?? antwoord.Alternatieven.FirstOrDefault();
        var slot = toewijzing is null ? null : NaarSlot(toewijzing, gebruikelijkeAanvang);
        if (slot is null)
            return new VeldUitkomst(VeldOordeel.Vol, null, false, antwoord.Reden ?? "Geen veld beschikbaar op deze dag.");

        if (!clubGedekt)
            return new VeldUitkomst(VeldOordeel.Voorlopig, slot, oefenwedstrijdUitgesloten,
                "De veldbezetting is voor deze datum niet recent opgehaald, dus nog niet zeker.");

        return new VeldUitkomst(VeldOordeel.Slot, slot, oefenwedstrijdUitgesloten, null);
    }

    private static VeldSlot? NaarSlot(SlotToewijzing toewijzing, TimeOnly? gebruikelijk)
    {
        if (!TimeOnly.TryParse(toewijzing.AanvangsTijd, CultureInfo.InvariantCulture, out var aanvang))
            return null;
        var afwijkend = gebruikelijk.HasValue && gebruikelijk.Value != aanvang;
        return new VeldSlot(toewijzing.VeldNaam, aanvang, afwijkend);
    }
}
