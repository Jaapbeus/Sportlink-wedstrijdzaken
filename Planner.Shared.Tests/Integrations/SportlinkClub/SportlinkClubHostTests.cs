using System.Reflection;
using AwesomeAssertions;
using Planner.Shared.Integrations.SportlinkClub;
using Xunit;

namespace Planner.Shared.Tests.Integrations.SportlinkClub;

/// <summary>#2109: de oude host stuurt elk API-pad door naar de homepage. Geen enkel endpoint in de
/// Sportlink-client mag nog een eigen host dragen naast <see cref="SportlinkClubHttp.ApiBasis"/>.</summary>
public class SportlinkClubHostTests
{
    [Fact]
    public void ElkNavajoEndpoint_GebruiktDeGedeeldeApiBasis()
    {
        var endpoints = typeof(SportlinkClubHttp).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(SportlinkClubHttp).Namespace)
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Where(w => w.Contains("/navajo/", StringComparison.Ordinal))
            .ToList();

        endpoints.Should().HaveCountGreaterThan(10);
        endpoints.Should().OnlyContain(url =>
            url.StartsWith("https://clubweb.sportlink.com/navajo/entity/common/clubweb/", StringComparison.Ordinal));
    }
}
