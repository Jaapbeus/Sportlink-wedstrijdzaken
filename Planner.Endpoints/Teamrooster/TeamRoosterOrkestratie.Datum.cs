using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

// De beoordeling van één gewenste datum voor het e-mailantwoord (#2032), ook als die datum geen speeldag is.
public static partial class TeamRoosterOrkestratie
{
    /// <summary>
    /// Beoordeelt <paramref name="datum"/> voor de gekozen wedstrijd (<see cref="TeamRoosterVraag.Wedstrijdcode"/>) met de
    /// rijregels van het raster: bezet, programma onbekend (geen of verouderde dekking, niet gepubliceerd) of vrij met het
    /// KNVB-oordeel en wie beslist. <c>null</c> als team of seizoen ontbreekt.
    /// </summary>
    public static async Task<RoosterDatumBeoordeling?> HaalDatumBeoordelingOpAsync(
        ITeamRoosterPoort poort, TeamRoosterVraag vraag, DateOnly datum, DateOnly vandaag, DateTimeOffset nuUtc)
    {
        var (_, voorbereiding) = await BereidVoorAsync(poort, vraag, vandaag, nuUtc);
        return voorbereiding is null ? null : TeamRoosterBouwer.BeoordeelDatum(voorbereiding.Invoer, datum, voorbereiding.ClubHorizon);
    }
}
