using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BlazorAdmin.Shared;

public partial class EmailLogDetail
{
    [Inject] private EmailApiClient Api { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    [Parameter, EditorRequired] public EmailLogDetailDto Detail { get; set; } = default!;

    private string _opmerking = "";
    private string _kopie = "";
    private bool? _kopieGelukt;
    private bool _outlookBezig;
    private string? _outlookUrl;
    private string? _outlookFout;

    private IEnumerable<(string Titel, string Tekst)> TechnischeBlokken =>
    [
        ("AI-classificatie", EmailWeergave.LeesbareJson(Detail.GeextraheerdeData)),
        ("Uitkomst van de planner", EmailWeergave.LeesbareJson(Detail.PlannerResponse)),
        ("Antwoord (verzonden of concept)", EmailWeergave.ZonderHtml(Detail.AntwoordEmail))
    ];

    private static string TraceKop(EmailTraceDto trace)
        => $"Aangemaakt {EmailWeergave.Lokaal(trace.Aangemaakt)} · versie {trace.AppVersie}"
           + (string.IsNullOrEmpty(trace.SjabloonSleutel) ? "" : $" · sjabloon {trace.SjabloonSleutel}");

    private static string VerloopKlasse(VerloopStap stap) => stap.Niveau switch
    {
        EmailVerloop.Fout => "list-group-item d-flex list-group-item-danger",
        EmailVerloop.LetOp => "list-group-item d-flex list-group-item-warning",
        _ => "list-group-item d-flex"
    };

    // Geen await vóór het kopiëren: de browser staat het klembord alleen toe direct na de klik (#1461).
    private async Task KopieerAsync()
    {
        _kopie = EmailKopieTekst.Bouw(Detail, _opmerking, Guid.NewGuid().ToString("N")[..8]);
        try
        {
            await Js.InvokeVoidAsync("blazorHelpers.copyToClipboard", _kopie);
            _kopieGelukt = true;
        }
        catch (JSException)
        {
            _kopieGelukt = false;
        }
    }

    private async Task OpenInOutlookAsync()
    {
        _outlookBezig = true;
        _outlookFout = null;
        _outlookUrl = null;

        var r = await Api.GetEmailOutlookLinkAsync(Detail.Id);
        _outlookBezig = false;
        if (r is not { Success: true, Data.Url: { Length: > 0 } url })
        {
            _outlookFout = r.ErrorMessage ?? "Geen Outlook-link ontvangen.";
            return;
        }

        _outlookUrl = url;
        try
        {
            await Js.InvokeVoidAsync("blazorHelpers.openInNewTab", url);
        }
        catch (JSException)
        {
            // De zichtbare link hierboven blijft werken.
        }
    }
}
