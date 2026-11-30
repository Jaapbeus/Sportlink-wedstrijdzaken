namespace Planner.Shared.Teamrooster;

/// <summary>
/// Is een datum gedekt door een recente, geslaagde synchronisatie (#2032)? Van de jobs waarvan het bereik
/// de datum omvat telt alleen de laatst afgeronde; een mislukte of afgekapte job dekt niets en een te oude
/// job telt niet.
/// </summary>
public static class DekkingRegel
{
    public static DekkingUitkomst Beoordeel(
        IReadOnlyList<DekkingJob> jobs, DateOnly datum, DateTimeOffset nuUtc, TimeSpan maxLeeftijd)
    {
        var laatste = jobs
            .Where(j => j.BereikVan <= datum && datum <= j.BereikTotEnMet)
            .OrderByDescending(j => j.AfgerondOpUtc)
            .FirstOrDefault();

        if (laatste is null)
            return new DekkingUitkomst(false, null, "Voor deze datum zijn geen gegevens opgehaald.");
        if (!laatste.Geslaagd)
            return new DekkingUitkomst(false, laatste.AfgerondOpUtc, "De laatste ophaalronde voor deze datum is niet volledig gelukt.");
        if (nuUtc - laatste.AfgerondOpUtc > maxLeeftijd)
            return new DekkingUitkomst(false, laatste.AfgerondOpUtc, "De gegevens voor deze datum zijn te oud.");
        return new DekkingUitkomst(true, laatste.AfgerondOpUtc, null);
    }
}
