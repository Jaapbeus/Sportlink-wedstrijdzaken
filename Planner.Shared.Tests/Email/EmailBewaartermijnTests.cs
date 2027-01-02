using AwesomeAssertions;
using Planner.Shared.Email;
using Xunit;

namespace Planner.Shared.Tests.Email;

/// <summary>De bewaartermijn van 30 dagen en de kortere innamegrens van 29 dagen (#2107).</summary>
public sealed class EmailBewaartermijnTests
{
    private static readonly DateTime Nu = new(2026, 7, 31, 12, 30, 5, DateTimeKind.Utc);

    [Fact]
    public void Bewaartermijn_IsDertigDagen() => EmailBewaartermijn.Dagen.Should().Be(30);

    [Fact]
    public void Innamegrens_IsKorterDanDeBewaartermijn()
    {
        EmailBewaartermijn.InnameDagen.Should().Be(29);
        EmailBewaartermijn.InnameDagen.Should().BeLessThan(EmailBewaartermijn.Dagen,
            "anders kan de rij van een antwoord verdwijnen terwijl het bericht nog in verwerking is");
    }

    [Fact]
    public void OngelezenFilter_ZetDeSorteereigenschapVoorop_MetUtcGrens()
        => EmailBewaartermijn.OngelezenFilter(Nu)
            .Should().Be("receivedDateTime ge 2026-07-02T12:30:05Z and isRead eq false");

    [Theory]
    [InlineData(-29, -1, true)]  // net over de grens
    [InlineData(-29, 0, false)]  // precies op de grens
    [InlineData(-29, 1, false)]  // net binnen de grens
    [InlineData(-30, 0, true)]
    [InlineData(-1, 0, false)]
    public void IsTeOud_GrensOpDeInnamegrens(int dagen, int seconden, bool verwacht)
        => EmailBewaartermijn.IsTeOud(Nu.AddDays(dagen).AddSeconds(seconden), Nu).Should().Be(verwacht);

    [Fact]
    public void IsTeOud_ZonderOntvangstdatum_NietTeOud()
        => EmailBewaartermijn.IsTeOud(DateTime.MinValue, Nu).Should().BeFalse("het serverfilter heeft de grens dan al bewaakt");
}
