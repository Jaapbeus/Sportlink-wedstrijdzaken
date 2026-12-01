// Gedeelde bron (#1856, #2032): de zuivere opbouw van het teamschema, door beide databasetiers link-gecompileerd.
// De tiers leveren alleen de wedstrijden uit hun eigen database; de zaterdagenlus en de status per zaterdag staan hier.
#if PLANNER_DTO_POSTGRES
namespace FunctionApp.Postgres.Planner;
#else
namespace SportlinkFunction.Planner;
#endif

internal static class TeamScheduleBouwer
{
    /// <summary>
    /// Alle zaterdagen vanaf <paramref name="vandaag"/> tot en met <paramref name="seizoenEinde"/>: "bezet" bij een
    /// competitie- of bekerwedstrijd, "oefenwedstrijd" bij alleen een oefenwedstrijd, anders "vrij".
    /// </summary>
    internal static TeamScheduleResponse Bouw(
        string team, DateOnly vandaag, DateOnly seizoenEinde, List<TeamScheduleWedstrijd> wedstrijden)
    {
        var zaterdagen = new List<TeamScheduleZaterdag>();
        var zaterdag = vandaag;
        while (zaterdag.DayOfWeek != DayOfWeek.Saturday)
            zaterdag = zaterdag.AddDays(1);

        for (; zaterdag <= seizoenEinde; zaterdag = zaterdag.AddDays(7))
        {
            var datum = zaterdag.ToString("yyyy-MM-dd");
            var opDeDag = wedstrijden.Where(w => w.Datum == datum).ToList();
            var bezet = opDeDag.FirstOrDefault(w => w.Type is "competitie" or "beker");
            var oefen = bezet is null ? opDeDag.FirstOrDefault(w => w.Type == "oefenwedstrijd") : null;
            zaterdagen.Add(new TeamScheduleZaterdag
            {
                Datum = datum,
                Status = bezet is not null ? "bezet" : oefen is not null ? "oefenwedstrijd" : "vrij",
                BezetDoor = bezet ?? oefen,
            });
        }

        return new TeamScheduleResponse
        {
            Team = team,
            SeizoenEinde = seizoenEinde.ToString("yyyy-MM-dd"),
            Zaterdagen = zaterdagen,
            Wedstrijden = wedstrijden,
        };
    }
}
