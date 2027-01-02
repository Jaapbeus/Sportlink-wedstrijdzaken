using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Admin;
using Planner.Endpoints.Http;
using System.Text;
using Xunit;

namespace Planner.Endpoints.Tests.Admin;

public class EmailTestEndpointCoreRequestTests
{
    [Fact]
    public async Task LeesRequest_GeldigeJson_LeestDto()
    {
        var result = await Lees(Request("{\"body\":\"test\"}"));

        result.Fout.Should().BeNull();
        result.Dto!.Body.Should().Be("test");
    }

    [Fact]
    public async Task LeesRequest_OngeldigeJson_GeeftVeilige400()
    {
        var result = await Lees(Request("{kapot"));

        result.Dto.Should().BeNull();
        result.Fout.Should().BeOfType<BadRequestObjectResult>();
        Newtonsoft.Json.JsonConvert.SerializeObject(result.Fout).Should().NotContain("kapot");
    }

    [Fact]
    public async Task LeesRequest_BovenBytegrens_GeeftVaste413()
    {
        var content = "{" + new string('x', BoundedRequestBodyReader.DefaultJsonMaxBytes) + "}";

        var result = await Lees(Request(content));

        result.Dto.Should().BeNull();
        result.Fout.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(413);
        Newtonsoft.Json.JsonConvert.SerializeObject(result.Fout).Should().NotContain("x");
    }

    [Fact]
    public async Task OpgeslagenBericht_KomtUitDeDatabase_EnNietUitDeRequest()
    {
        var ontvangen = new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Unspecified);
        var rij = Rij();
        rij["OntvangstDatum"] = ontvangen;

        var (dto, fout) = await Lees(Request(
            "{\"verwerkingId\":7,\"body\":\"vals\",\"afzender\":\"vals@allstars-fc.test\",\"ontvangenOpUtc\":\"2020-01-01T00:00:00Z\"}"), rij);

        fout.Should().BeNull();
        dto!.Body.Should().Be("Kunnen we zaterdag spelen?");
        dto.Afzender.Should().Be("trainer@allstars-fc.test");
        dto.OntvangstDatum.Should().Be(ontvangen).And.BeIn(DateTimeKind.Utc);
        using (dto.RekenVanafOntvangst())
            global::Planner.Shared.NederlandseBedrijfsKlok.Vandaag().Should().Be(new DateOnly(2026, 11, 20));
    }

    [Fact]
    public async Task VrijeInvoer_NegeertEenMeegestuurdOntvangstmoment_EnLeestDeDatabaseNiet()
    {
        var (dto, _) = await EmailTestEndpointCore.LeesRequestAsync(
            Request("{\"body\":\"test\",\"ontvangenOpUtc\":\"2020-01-01T00:00:00Z\"}"),
            _ => throw new InvalidOperationException("geen database"), () => throw new InvalidOperationException("geen database"));

        dto!.OntvangenOpUtc.Should().BeNull();
        dto.RekenVanafOntvangst().Should().BeNull();
    }

    [Fact]
    public async Task OnbekendBericht_Geeft404()
        => (await Lees(Request("{\"verwerkingId\":7}"))).Fout.Should().BeOfType<NotFoundObjectResult>();

    [Theory]
    [InlineData("UitgeslotenAdres", "tekst", "")]
    [InlineData("AutomatischeAfzender", "tekst", "")]
    [InlineData("BeschikbaarheidCheck", "tekst", "TRAINER@allstars-fc.test")]
    [InlineData("BeschikbaarheidCheck", " ", "")]
    [InlineData("BeschikbaarheidCheck", null, "")]
    public async Task UitgeslotenAutomatischOfLeeg_GaatNietNaarDeAi(string type, string? body, string uitgesloten)
    {
        var rij = Rij();
        rij["VerzoekType"] = type;
        rij["EmailBody"] = body;

        var (dto, fout) = await Lees(Request("{\"verwerkingId\":7}"), rij, uitgesloten);

        dto.Should().BeNull();
        fout.Should().BeOfType<ConflictObjectResult>();
    }

    [Theory]
    [InlineData(null, false, 1)]
    [InlineData(null, true, 0)]
    [InlineData(7, false, 0)]
    [InlineData(7, true, 0)]
    public async Task LegeTeamlijst_WordtAlleenBijVrijeInvoerOpgebouwd(int? verwerkingId, bool heeftTeams, int verwacht)
    {
        var opgebouwd = 0;

        await EmailTestEndpointCore.ZorgVoorTeamlijstAsync(new TestEmailRequest { VerwerkingId = verwerkingId },
            () => Task.FromResult(heeftTeams), () => { opgebouwd++; return Task.CompletedTask; });

        opgebouwd.Should().Be(verwacht, "een bericht uit het e-maillog schrijft nooit iets (#2112)");
    }

    private static Dictionary<string, object?> Rij() => new()
    {
        ["Afzender"] = "trainer@allstars-fc.test", ["Onderwerp"] = "Oefenwedstrijd", ["EmailBody"] = "Kunnen we zaterdag spelen?",
        ["VerzoekType"] = "BeschikbaarheidCheck", ["OntvangstDatum"] = new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc)
    };

    private static Task<(TestEmailRequest? Dto, IActionResult? Fout)> Lees(
        HttpRequest request, Dictionary<string, object?>? rij = null, string uitgesloten = "")
        => EmailTestEndpointCore.LeesRequestAsync(request,
            id => Task.FromResult(id == 7 ? rij : null), () => Task.FromResult(new HashSet<string> { uitgesloten }));

    private static HttpRequest Request(string body)
    {
        var context = new DefaultHttpContext();
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return context.Request;
    }
}
