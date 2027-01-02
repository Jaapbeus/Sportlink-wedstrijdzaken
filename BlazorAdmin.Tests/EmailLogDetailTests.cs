using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using BlazorAdmin.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>#2107: de details van het e-maillog tonen nooit een andere regel en mailinhoud nooit als markup.</summary>
public class EmailLogDetailTests
{
    [Fact]
    public async Task TrageEersteAanvraag_OverschrijftDeTweedeRegelNiet()
    {
        var handler = new Gestuurd();
        var lijst = MaakLijst(handler, 1, 2);

        var eerste = Roep(lijst, "WisselDetailAsync", 1);
        var tweede = Roep(lijst, "WisselDetailAsync", 2);
        handler.Klaar(2);
        await tweede;
        handler.Klaar(1);
        await eerste;

        Lees<EmailLogDetailDto>(lijst, "_detail")!.Id.Should().Be(2);
    }

    [Fact]
    public async Task ListZonderDeGeopendeRegel_SluitDeDetails()
    {
        var handler = new Gestuurd();
        var lijst = MaakLijst(handler, 1);
        var open = Roep(lijst, "WisselDetailAsync", 1);
        handler.Klaar(1);
        await open;

        Zet(lijst, nameof(EmailLogLijst.Items), new List<EmailLogDto> { new() { Id = 9 } });
        typeof(EmailLogLijst).GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(lijst, null);

        Lees<EmailLogDetailDto>(lijst, "_detail").Should().BeNull();
        Lees<int?>(lijst, "_openId").Should().BeNull();
    }

    [Fact]
    public async Task Detail_ToontMailinhoudAlsTekstNietAlsMarkup()
    {
        var detail = EmailLogWeergaveTests.Voorbeeld();
        detail.EmailBody = "<img src=x onerror=alert(1)>";
        detail.Trace = null;
        using var client = new HttpClient(new Gestuurd()) { BaseAddress = new Uri("http://localhost/") };
        await using var services = new ServiceCollection()
            .AddSingleton(new EmailApiClient(new AdminApiTransport(client)))
            .AddSingleton<IJSRuntime>(new WeigerendeJs())
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);

        var html = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<EmailLogDetail>(
            ParameterView.FromDictionary(new Dictionary<string, object?> { ["Detail"] = detail }))).ToHtmlString());

        html.Should().Contain("&lt;img src=x").And.NotContain("<img")
            .And.Contain("Open in Outlook").And.Contain("Verloop").And.Contain("Technisch")
            .And.Contain("Kopieer voor Claude").And.Contain("persoonsgegevens");
    }

    [Fact]
    public async Task Kopieren_GeweigerdKlembord_MeldtMisluktEnBewaartDeTekst()
    {
        var component = new EmailLogDetail { };
        Zet(component, "Detail", EmailLogWeergaveTests.Voorbeeld());
        Zet(component, "Js", new WeigerendeJs());

        await Roep(component, "KopieerAsync");

        Lees<bool?>(component, "_kopieGelukt").Should().BeFalse();
        Lees<string>(component, "_kopie").Should().Contain("Verwerking-id: 12");
    }

    private static EmailLogLijst MaakLijst(HttpMessageHandler handler, params int[] ids)
    {
        var lijst = new EmailLogLijst();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        Zet(lijst, "Api", new EmailApiClient(new AdminApiTransport(client)));
        Zet(lijst, nameof(EmailLogLijst.Items), ids.Select(i => new EmailLogDto { Id = i }).ToList());
        return lijst;
    }

    private const BindingFlags Alles = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static void Zet(object doel, string eigenschap, object waarde)
        => doel.GetType().GetProperty(eigenschap, Alles)!.SetValue(doel, waarde);

    private static T? Lees<T>(object doel, string veld)
        => (T?)doel.GetType().GetField(veld, Alles)!.GetValue(doel);

    private static Task Roep(object doel, string methode, params object[] argumenten)
        => (Task)doel.GetType().GetMethod(methode, Alles)!.Invoke(doel, argumenten)!;

    private sealed class Gestuurd : HttpMessageHandler
    {
        private readonly Dictionary<int, TaskCompletionSource> _wachten = new();

        public void Klaar(int id) => _wachten[id].SetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var id = int.Parse(request.RequestUri!.Segments[^1]);
            var wacht = _wachten[id] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await wacht.Task;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new EmailLogDetailDto { Id = id }) };
        }
    }

    private sealed class WeigerendeJs : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => throw new JSException("geweigerd");
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args)
            => throw new JSException("geweigerd");
    }
}
