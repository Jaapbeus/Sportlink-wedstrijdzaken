using Planner.Shared.Sync;

namespace Planner.Shared.Teamrooster;

/// <summary>
/// Vertaalt een synchronisatiejob naar de datums die hij aantoonbaar volledig heeft opgehaald (#2032).
/// <para>
/// Grondslag: in <c>PostgresSyncPipeline.FetchProgrammaPhaseAsync</c> (en <c>SportlinkSyncPipeline</c>) wordt per
/// <c>weekOffset</c> van <c>fromWeekOffset</c> t/m <c>toWeekOffset</c> één venster opgevraagd met
/// <c>weekoffset={w}&amp;aantaldagen=<see cref="ProgrammaAfkapping.VensterDagen"/></c>. Volgens
/// <see cref="ProgrammaAfkapping"/> begint dat venster op het aanroepmoment (<c>nu + 7 dagen × w</c>) en duurt het
/// <c>aantaldagen</c> × 24 uur. De jobs lopen dus van <c>start + 7·van</c> tot <c>start + 7·tot + 8 dagen</c>.
/// </para>
/// <para>
/// Alleen kalenderdagen die daar geheel binnen vallen tellen: de dag van het beginmoment is maar deels opgehaald
/// (wat eerder die dag viel erbuiten) en de dag waarop het eindmoment valt ook. Dat is bewust voorzichtig: nooit raden.
/// Het beginmoment is het moment waarop de job startte; de eerste aanroep volgt iets later, wat de zekere marge van
/// een hele dag ruim afdekt. Datums zijn Nederlandse kalenderdatums.
/// </para>
/// <para>Alleen de status <c>succeeded</c> telt als geslaagd; <c>partial</c>, <c>failed</c>, <c>running</c> en <c>pending</c> niet.</para>
/// </summary>
public static class DekkingJobVertaling
{
    public const string StatusGeslaagd = "succeeded";

    public static DekkingJob Van(
        DateTimeOffset gestartOpUtc, DateTimeOffset afgerondOpUtc, int weekOffsetVan, int weekOffsetTot, string? status,
        int vensterDagen = ProgrammaAfkapping.VensterDagen)
    {
        var begin = gestartOpUtc.ToUniversalTime().AddDays(7 * weekOffsetVan);
        var eind = gestartOpUtc.ToUniversalTime().AddDays((7 * weekOffsetTot) + vensterDagen);
        var eersteVolleDag = DateOnly.FromDateTime(NederlandseBedrijfsKlok.NaarNederland(begin).DateTime).AddDays(1);
        var laatsteVolleDag = DateOnly.FromDateTime(NederlandseBedrijfsKlok.NaarNederland(eind).DateTime).AddDays(-1);
        var geslaagd = string.Equals(status?.Trim(), StatusGeslaagd, StringComparison.OrdinalIgnoreCase);
        return new DekkingJob(eersteVolleDag, laatsteVolleDag, geslaagd, afgerondOpUtc.ToUniversalTime());
    }
}
