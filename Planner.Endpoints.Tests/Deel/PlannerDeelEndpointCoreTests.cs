using Planner.Shared.Planning;
using System.Text;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Deel;
using Planner.Shared.Deel;
using Xunit;

namespace Planner.Endpoints.Tests.Deel;

/// <summary>#1364: de gedeelde ?format=/?tab=/datum-validatie en de HTML/PDF-respons van beide tiers.</summary>
public class PlannerDeelEndpointCoreTests
{
    private static readonly DateOnly Zaterdag = new(2026, 10, 3);

    private static PlannerShareModel Model(params PlannerShareWedstrijd[] regels) =>
        new("Veldbezetting op zaterdag 3 oktober 2026", "ALLSTARS", Zaterdag, regels);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("json")]
    [InlineData("JSON")]
    public void ControleerFormat_LeegOfJson_BlijftJson(string? rauw)
    {
        PlannerDeelEndpointCore.ControleerFormat(rauw, out var format).Should().BeNull();
        format.Should().BeNull();
    }

    [Theory]
    [InlineData("html", "html")]
    [InlineData("PDF", "pdf")]
    [InlineData(" pdf ", "pdf")]
    public void ControleerFormat_HtmlOfPdf_WordtGenormaliseerd(string rauw, string verwacht)
    {
        PlannerDeelEndpointCore.ControleerFormat(rauw, out var format).Should().BeNull();
        format.Should().Be(verwacht);
    }

    [Fact]
    public void ControleerFormat_Onbekend_Geeft400()
    {
        PlannerDeelEndpointCore.ControleerFormat("docx", out _).Should().BeOfType<BadRequestObjectResult>();
    }

    [Theory]
    [InlineData(null, PlanWeergave.Huidig)]
    [InlineData("huidig", PlanWeergave.Huidig)]
    [InlineData("Optimaal", PlanWeergave.Optimaal)]
    public void ControleerTab_GeldigeWaarden(string? rauw, PlanWeergave verwacht)
    {
        PlannerDeelEndpointCore.ControleerTab(rauw, out var weergave).Should().BeNull();
        weergave.Should().Be(verwacht);
    }

    [Fact]
    public void ControleerTab_Onbekend_Geeft400()
    {
        PlannerDeelEndpointCore.ControleerTab("morgen", out _).Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public void ControleerDatum_Geldig()
    {
        PlannerDeelEndpointCore.ControleerDatum("2026-10-03", out var datum).Should().BeNull();
        datum.Should().Be(Zaterdag);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("morgen")]
    [InlineData("03-10-2026")]
    [InlineData("2026-13-45")]
    public void ControleerDatum_Ongeldig_Geeft400(string? rauw)
    {
        PlannerDeelEndpointCore.ControleerDatum(rauw, out _).Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public void Maak_Pdf_GeeftPdfBytesMetContentTypeEnBestandsnaam()
    {
        var model = Model(new PlannerShareWedstrijd("09:30", "JO10-1", "Gasten JO10-2", "veld 3 A", "competitie", null));

        var result = PlannerDeelEndpointCore.Maak(model, PlannerDeelEndpointCore.FormatPdf, "veldbezetting", pdfToegestaan: true);

        var bestand = result.Should().BeOfType<FileContentResult>().Subject;
        bestand.ContentType.Should().Be("application/pdf");
        bestand.FileDownloadName.Should().Be("veldbezetting-2026-10-03.pdf");
        Encoding.ASCII.GetString(bestand.FileContents, 0, 5).Should().Be("%PDF-");
    }

    // #1461: HTML-export vanaf de API-origin → CSP + nosniff op de respons zelf.
    [Fact]
    public async Task Maak_Html_ZetCspEnNosniffHeaders()
    {
        var model = Model(new PlannerShareWedstrijd("09:30", "JO10-1", "Gasten JO10-2", "veld 3 A", "competitie", null));
        var result = PlannerDeelEndpointCore.Maak(model, PlannerDeelEndpointCore.FormatHtml, "veldbezetting", pdfToegestaan: false);
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        http.Response.Body = new MemoryStream();

        await result.ExecuteResultAsync(new Microsoft.AspNetCore.Mvc.ActionContext { HttpContext = http });

        http.Response.Headers["Content-Security-Policy"].ToString()
            .Should().Be("default-src 'none'; style-src 'unsafe-inline'; sandbox");
        http.Response.Headers["X-Content-Type-Options"].ToString().Should().Be("nosniff");
    }

    [Fact]
    public void Maak_Html_GeeftEenHtmlPaginaZonderScript()
    {
        var model = Model(new PlannerShareWedstrijd("09:30", "JO10-1", "Gasten JO10-2", "veld 3 A", "competitie", null));

        var result = PlannerDeelEndpointCore.Maak(model, PlannerDeelEndpointCore.FormatHtml, "veldbezetting", pdfToegestaan: false);

        var inhoud = result.Should().BeAssignableTo<ContentResult>().Subject;
        inhoud.ContentType.Should().StartWith("text/html");
        inhoud.Content.Should().Contain("JO10-1").And.Contain("Gasten JO10-2").And.NotContain("<script");
    }

    [Fact]
    public void Lees_ZonderFormat_IsJsonEnZonderDatumcontrole()
    {
        PlannerDeelEndpointCore.Lees(null, null, "geen-datum", out var verzoek).Should().BeNull();
        verzoek.Format.Should().BeNull();
        verzoek.VanVeldbezetting(new List<Regel>(), "ALLSTARS").Should().BeNull("zonder format blijft het de JSON-respons");
    }

    [Fact]
    public void Lees_PdfMetOngeldigeDatum_Geeft400()
    {
        PlannerDeelEndpointCore.Lees("pdf", null, "morgen", out _).Should().BeOfType<BadRequestObjectResult>();
        PlannerDeelEndpointCore.Lees("html", null, null, out _).Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public void Lees_OnbekendeTab_Geeft400()
    {
        PlannerDeelEndpointCore.Lees("pdf", "morgen", "2026-10-03", out _).Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task VanVeldbezetting_Pdf_GeeftPdfMetBestandsnaam()
    {
        PlannerDeelEndpointCore.Lees("pdf", null, "2026-10-03", out var verzoek).Should().BeNull();
        (await verzoek.WeigerPdfAsync(() => Task.FromResult(true))).Should().BeNull();

        var result = verzoek.VanVeldbezetting(new List<Regel> { new() }, "ALLSTARS");

        var bestand = result.Should().BeOfType<FileContentResult>().Subject;
        bestand.ContentType.Should().Be("application/pdf");
        bestand.FileDownloadName.Should().Be("veldbezetting-2026-10-03.pdf");
        Encoding.ASCII.GetString(bestand.FileContents, 0, 5).Should().Be("%PDF-");
    }

    [Theory]
    [InlineData("html")]
    [InlineData("pdf")]
    public void VanVeldbezetting_WeigertDelenTijdensUitval(string format)
    {
        PlannerDeelEndpointCore.Lees(format, null, "2026-10-03", out var verzoek).Should().BeNull();
        verzoek.VanVeldbezetting(Array.Empty<Regel>(), "ALLSTARS",
            SportlinkVeldplannerStatus.Terugval(SportlinkVeldplannerStatus.RedenNetwerkFout))
            .Should().BeOfType<ConflictObjectResult>();
    }

    // #1459: PDF-export staat per club standaard uit → 409; json/html lezen de instelling niet eens.
    [Fact]
    public async Task WeigerPdf_ClubInstellingUit_Geeft409EnMaaktGeenPdf()
    {
        PlannerDeelEndpointCore.Lees("pdf", null, "2026-10-03", out var verzoek).Should().BeNull();

        var geweigerd = await verzoek.WeigerPdfAsync(() => Task.FromResult(false));

        geweigerd.Should().BeOfType<ConflictObjectResult>();
        verzoek.PdfToegestaan.Should().BeFalse();
        var act = () => verzoek.VanVeldbezetting(new List<Regel> { new() }, "ALLSTARS");
        act.Should().Throw<InvalidOperationException>("zonder bevestigde licentie komt er nooit een PDF uit");
    }

    [Theory]
    [InlineData("pdf", false, 409, false)]
    [InlineData("pdf", true, null, true)]
    [InlineData("html", false, null, false)]
    [InlineData(null, false, null, false)]
    public async Task BeslisPdf_IsDeEneBeslissingVoorElkDeelEndpoint(string? format, bool ingeschakeld, int? status, bool toegestaan)
    {
        var (weigering, pdfToegestaan) = await PlannerDeelEndpointCore.BeslisPdfAsync(format, () => Task.FromResult(ingeschakeld));

        pdfToegestaan.Should().Be(toegestaan);
        if (status == null) weigering.Should().BeNull();
        else weigering.Should().BeOfType<ConflictObjectResult>().Which.StatusCode.Should().Be(status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PdfExportStatus_GeeftDeClubinstellingTerug(bool ingeschakeld)
    {
        var result = await PlannerDeelEndpointCore.PdfExportStatusAsync(() => Task.FromResult(ingeschakeld));

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value!.GetType().GetProperty("pdfExportIngeschakeld")!.GetValue(ok.Value).Should().Be(ingeschakeld);
    }

    [Fact]
    public async Task WeigerPdf_ClubInstellingAan_LaatPdfToe()
    {
        PlannerDeelEndpointCore.Lees("pdf", null, "2026-10-03", out var verzoek).Should().BeNull();

        (await verzoek.WeigerPdfAsync(() => Task.FromResult(true))).Should().BeNull();

        verzoek.PdfToegestaan.Should().BeTrue();
    }

    [Theory]
    [InlineData("html")]
    [InlineData(null)]
    public async Task WeigerPdf_HtmlOfJson_LeestDeInstellingNiet(string? format)
    {
        PlannerDeelEndpointCore.Lees(format, null, "2026-10-03", out var verzoek).Should().BeNull();

        var gelezen = false;
        (await verzoek.WeigerPdfAsync(() => { gelezen = true; return Task.FromResult(false); })).Should().BeNull();

        gelezen.Should().BeFalse();
    }

    [Theory]
    [InlineData("huidig", "huidige-planning-2026-10-03.pdf", "09:00")]
    [InlineData("optimaal", "optimale-planning-2026-10-03.pdf", "08:30")]
    public async Task VanPlan_KiestDeGevraagdeTab(string tab, string bestandsnaam, string verwachteTijd)
    {
        PlannerDeelEndpointCore.Lees("pdf", tab, "2026-10-03", out var pdf).Should().BeNull();
        (await pdf.WeigerPdfAsync(() => Task.FromResult(true))).Should().BeNull();
        PlannerDeelEndpointCore.Lees("html", tab, "2026-10-03", out var html).Should().BeNull();
        var wedstrijden = new List<PlanRegel> { new() };

        pdf.VanPlan(wedstrijden, "ALLSTARS").Should().BeOfType<FileContentResult>()
            .Which.FileDownloadName.Should().Be(bestandsnaam);
        html.VanPlan(wedstrijden, "ALLSTARS").Should().BeAssignableTo<ContentResult>()
            .Which.Content.Should().Contain(verwachteTijd);
    }

    private sealed class Regel : IVeldbezettingRegel
    {
        public string? AanvangsTijd => "09:30";
        public string TeamNaam => "JO10-1";
        public string Wedstrijd => "AllStars JO10-1 - Gasten JO10-2";
        public string? Uitteam => "Gasten JO10-2";
        public string? Veld => "veld 3 A";
        public string? Competitiesoort => "competitie";
        public string? Tegenstander => null;
        public bool NietInSportlink => false;
    }

    private sealed class PlanRegel : IPlanWedstrijdRegel
    {
        public string TeamNaam => "JO10-1";
        public string Wedstrijd => "AllStars JO10-1 - Gasten JO10-2";
        public string? Competitiesoort => "competitie";
        public string? HuidigeTijd => "09:00";
        public string? HuidigeVeld => "veld 1";
        public string? OptimaalTijd => "08:30";
        public string? OptimaalVeld => "veld 2";
    }

    [Fact]
    public async Task VerwerkAsync_OngeldigFormat_Geeft400_ZonderHalen()
    {
        var gehaald = false;
        var r = await PlannerDeelEndpointCore.VerwerkAsync<int>("xml", null, null, () => Task.FromResult(true),
            () => { gehaald = true; return Task.FromResult(1); }, (_, _) => null, d => new OkObjectResult(d));
        r.Should().BeOfType<BadRequestObjectResult>();
        gehaald.Should().BeFalse();
    }

    [Fact]
    public async Task VerwerkAsync_PdfUit_Geeft409_ZonderHalen()
    {
        var gehaald = false;
        var r = await PlannerDeelEndpointCore.VerwerkAsync<int>("pdf", null, "2026-10-03", () => Task.FromResult(false),
            () => { gehaald = true; return Task.FromResult(1); }, (_, _) => null, d => new OkObjectResult(d));
        r.Should().BeOfType<ConflictObjectResult>();
        gehaald.Should().BeFalse();
    }

    [Fact]
    public async Task VerwerkAsync_ZonderFormat_GeeftJson_ZonderPdfInstellingTeLezen()
    {
        var r = await PlannerDeelEndpointCore.VerwerkAsync("", null, null,
            () => throw new InvalidOperationException("niet verwacht"),
            () => Task.FromResult(7), (_, _) => null, d => new OkObjectResult(d));
        r.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(7);
    }

    [Fact]
    public async Task VerwerkAsync_Html_GeeftDeelDocument()
    {
        var sentinel = new OkObjectResult("deel");
        var r = await PlannerDeelEndpointCore.VerwerkAsync("html", null, "2026-10-03", () => Task.FromResult(false),
            () => Task.FromResult(7), (_, _) => sentinel, d => new OkObjectResult(d));
        r.Should().BeSameAs(sentinel);
    }
}
