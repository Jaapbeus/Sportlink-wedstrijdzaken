using System.Text.RegularExpressions;
using Xunit;

namespace Planner.Endpoints.Tests.Sportlink;

public sealed class PlanningMutatieRouteTests
{
    private static readonly (string Bestand, string Route)[] Mutaties =
    [
        ("SportlinkMatchFunction.cs", "sportlink/match/{wedstrijdcode}/dressingrooms"),
        ("SportlinkMatchFunction.cs", "sportlink/match/{wedstrijdcode}/field"),
        ("SportlinkMatchFunction.cs", "sportlink/match/{wedstrijdcode}/officials"),
        ("SportlinkMatchFunction.cs", "sportlink/match/{wedstrijdcode}/change-request"),
        ("SportlinkAuditFunction.cs", "sportlink/audit/{id:long}/notitie"),
        ("SportlinkClubMatchFunction.cs", "sportlink/club-match"),
        ("SportlinkClubMatchFunction.cs", "sportlink/club-match/{publicMatchId}")
    ];

    [Theory]
    [InlineData("FunctionApp")]
    [InlineData("FunctionApp.Postgres")]
    public void PlanningRoutes_GevenDeFunctiecontextDoor(string tier)
    {
        var repo = VindRepository();
        foreach (var (bestand, route) in Mutaties)
        {
            var bron = File.ReadAllText(Path.Combine(repo, tier, "Sportlink", bestand));
            var methode = Assert.Single(Regex.Split(bron, @"(?m)^\s*\[Function\("),
                deel => deel.Contains($"Route = \"{route}\"", StringComparison.Ordinal));
            Assert.Matches(@"SportlinkEndpointSupport\.ExecuteWedstrijdzakenAsync\([^\r\n]+planningContext:\s*context", methode);
        }
    }

    private static string VindRepository()
    {
        for (DirectoryInfo? map = new DirectoryInfo(AppContext.BaseDirectory); map != null; map = map.Parent)
        {
            if (Directory.Exists(Path.Combine(map.FullName, "FunctionApp.Postgres", "Sportlink")))
                return map.FullName;
        }
        throw new DirectoryNotFoundException("Repository voor de Planning-routetest niet gevonden.");
    }
}
