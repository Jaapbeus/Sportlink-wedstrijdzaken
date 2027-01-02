using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using BlazorAdmin.Shared;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>#2112: de proefrun stuurt alleen het verwerkings-id en laat een eerder resultaat staan als hij mislukt.</summary>
public class EmailLogHerbeoordelingTests
{
    [Fact]
    public async Task Beoordelen_StuurtAlleenHetId_EnToontHetNieuweAntwoord()
    {
        var server = new Server();
        var component = Maak(server);

        await BeoordeelAsync(component);

        using var verzonden = JsonDocument.Parse(server.Body!);
        server.Pad.Should().Be("/api/test/email");
        verzonden.RootElement.GetProperty("verwerkingId").GetInt32().Should().Be(12);
        verzonden.RootElement.EnumerateObject().Where(p => p.Value.ValueKind != JsonValueKind.Null)
            .Should().ContainSingle("de mailinhoud blijft op de server");
        Lees<TestEmailResponse>(component, "_resultaat")!.VoorbeeldAntwoord!.Body.Should().Be("nieuw");
        Lees<bool>(component, "_bezig").Should().BeFalse();
    }

    [Fact]
    public async Task MislukteProefrun_ToontDeUitleg_EnBewaartHetVorigeResultaat()
    {
        var server = new Server();
        var component = Maak(server);
        await BeoordeelAsync(component);
        server.Status = HttpStatusCode.Conflict;

        await BeoordeelAsync(component);

        Lees<string>(component, "_fout").Should().Contain("gaat niet naar de AI");
        Lees<TestEmailResponse>(component, "_resultaat").Should().NotBeNull();
    }

    private static EmailLogHerbeoordeling Maak(Server server)
    {
        var component = new EmailLogHerbeoordeling();
        var client = new HttpClient(server) { BaseAddress = new Uri("http://localhost/") };
        typeof(EmailLogHerbeoordeling).GetProperty("Api", Alles)!.SetValue(component, new EmailApiClient(new AdminApiTransport(client)));
        typeof(EmailLogHerbeoordeling).GetProperty("Detail", Alles)!.SetValue(component, EmailLogWeergaveTests.Voorbeeld());
        return component;
    }

    private const BindingFlags Alles = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static Task BeoordeelAsync(EmailLogHerbeoordeling component)
        => (Task)typeof(EmailLogHerbeoordeling).GetMethod("BeoordeelAsync", Alles)!.Invoke(component, null)!;

    private static T? Lees<T>(object doel, string veld) => (T?)doel.GetType().GetField(veld, Alles)!.GetValue(doel);

    private sealed class Server : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string? Body { get; private set; }
        public string? Pad { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Pad = request.RequestUri!.AbsolutePath;
            Body = await request.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(Status)
            {
                Content = Status == HttpStatusCode.OK
                    ? JsonContent.Create(new TestEmailResponse { DryRun = true, VoorbeeldAntwoord = new() { Body = "nieuw" } })
                    : JsonContent.Create(new { error = "Dit bericht gaat niet naar de AI: de afzender is uitgesloten of automatisch." })
            };
        }
    }
}
