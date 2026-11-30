using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

// Het KNVB-oordeel over één gewenste datum voor het e-mailantwoord (#2032), ook als die datum geen speeldag is.
public static partial class TeamRoosterOrkestratie
{
    /// <summary>
    /// Het KNVB-oordeel van de gekozen wedstrijd (<see cref="TeamRoosterVraag.Wedstrijdcode"/>) voor <paramref name="datum"/>.
    /// Staat de datum als vrije speeldag in het raster, dan is dat de uitkomst van het raster; anders beoordeelt de regelset
    /// van het seizoen de datum rechtstreeks. <c>null</c> als team, seizoen of wedstrijd ontbreekt.
    /// </summary>
    public static async Task<KnvbUitkomst?> HaalDatumOordeelOpAsync(
        ITeamRoosterPoort poort, TeamRoosterVraag vraag, DateOnly datum, DateOnly vandaag, DateTimeOffset nuUtc)
    {
        var (_, voorbereiding) = await BereidVoorAsync(poort, vraag, vandaag, nuUtc);
        if (voorbereiding is null)
            return null;

        var resultaat = TeamRoosterBouwer.Bouw(voorbereiding.Invoer);
        var rij = resultaat.Dagen.FirstOrDefault(d => d.Datum == datum && !d.Doordeweeks);
        if (rij?.Knvb is { } uitRij)
            return uitRij;
        if (rij is not null || resultaat.GekozenWedstrijd is not { } gekozen)
            return null;

        var invoer = voorbereiding.Invoer;
        if (invoer.Regelset is null)
            return new KnvbUitkomst(DatumOordeel.Onbekend, WieBeslist.Onbekend, AkkoordNodig.Geen, null,
                "Voor dit seizoen zijn de verplaatsingsregels nog niet bekend.", false);

        var context = TeamRoosterBouwer.MaakContext(invoer, gekozen);
        return invoer.Regelset.Beoordeel(context, datum, invoer.Kalender, invoer.Perioden, vandaag);
    }
}
