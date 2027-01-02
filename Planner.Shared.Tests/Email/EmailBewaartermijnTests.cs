using AwesomeAssertions;
using Planner.Shared.Email;
using Xunit;

namespace Planner.Shared.Tests.Email;

/// <summary>De ene bewaartermijn van 30 dagen en de leeftijdsgrens die daaruit volgt (#2107).</summary>
public sealed class EmailBewaartermijnTests
{
    private static readonly DateTime Nu = new(2026, 7, 31, 12, 30, 5, DateTimeKind.Utc);

    [Fact]
    public void Bewaartermijn_IsDertigDagen() => EmailBewaartermijn.Dagen.Should().Be(30);

    [Fact]
    public void OngelezenFilter_ZetDeSorteereigenschapVoorop_MetUtcGrens()
        => EmailBewaartermijn.OngelezenFilter(Nu)
            .Should().Be("receivedDateTime ge 2026-07-01T12:30:05Z and isRead eq false");

    [Theory]
    [InlineData(-31, true)]
    [InlineData(-30, false)]
    [InlineData(-1, false)]
    public void IsTeOud_GrensOpDeBewaartermijn(int dagen, bool verwacht)
        => EmailBewaartermijn.IsTeOud(Nu.AddDays(dagen), Nu).Should().Be(verwacht);

    [Fact]
    public void IsTeOud_ZonderOntvangstdatum_NietTeOud()
        => EmailBewaartermijn.IsTeOud(DateTime.MinValue, Nu).Should().BeFalse("het serverfilter heeft de grens dan al bewaakt");
}
