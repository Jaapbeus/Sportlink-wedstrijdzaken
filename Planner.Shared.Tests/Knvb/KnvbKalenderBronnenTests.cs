using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;

namespace Planner.Shared.Tests.KnvbRegels;

public class KnvbKalenderBronnenTests
{
    [Fact]
    public void PdfUrl_AlleRegiosVanElkSeizoenVolgenHetGepubliceerdeArchief()
    {
        var archief = Archiefmap();
        var seizoenmappen = Directory.GetDirectories(archief);
        seizoenmappen.Should().NotBeEmpty();
        foreach (var map in seizoenmappen)
        {
            var jaren = Path.GetFileName(map);
            var seizoen = jaren.Replace('-', '/');
            foreach (var regio in KnvbKalenderRegios.Alle)
            {
                var slug = regio == "LandelijkJeugd" ? "landelijk-jeugd" : regio.ToLowerInvariant();
                var pdf = $"speeldagenkalender-veld-{slug}-{jaren}.pdf";
                if (!File.Exists(Path.Combine(map, pdf)) && regio is "Noord" or "Oost")
                    pdf = $"speeldagenkalender-veld-noord-oost-{jaren}.pdf";

                var verwacht = File.Exists(Path.Combine(map, pdf)) ? $"knvb-speeldagenkalenders/{jaren}/{pdf}" : null;
                KnvbKalenderBronnen.PdfUrl(seizoen, regio).Should().Be(verwacht, $"{regio} in {seizoen}");
            }
        }
    }

    [Fact]
    public void PdfUrl_NieuwSeizoenGebruiktEigenBestandVervolgensGedeeldBestand()
    {
        const string eigen = "2040-2041/speeldagenkalender-veld-oost-2040-2041.pdf";
        const string gedeeld = "2040-2041/speeldagenkalender-veld-noord-oost-2040-2041.pdf";
        var archief = new HashSet<string> { eigen, gedeeld };

        KnvbKalenderBronnen.PdfUrl("2040/2041", "Oost", archief).Should().Be($"knvb-speeldagenkalenders/{eigen}");
        KnvbKalenderBronnen.PdfUrl("2040/2041", "Noord", archief).Should().Be($"knvb-speeldagenkalenders/{gedeeld}");
        KnvbKalenderBronnen.PdfUrl("2040/2041", "West", archief).Should().BeNull();
        KnvbKalenderBronnen.PdfUrl("2041/2042", "Oost", archief).Should().BeNull();
    }

    private static string Archiefmap()
    {
        for (var map = new DirectoryInfo(AppContext.BaseDirectory); map is not null; map = map.Parent)
        {
            var archief = Path.Combine(map.FullName, "docs", "knvb-speeldagenkalenders");
            if (Directory.Exists(archief)) return archief;
        }
        throw new DirectoryNotFoundException("Het KNVB-kalenderarchief is niet gevonden.");
    }
}
