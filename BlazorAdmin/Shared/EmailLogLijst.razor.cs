using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;

namespace BlazorAdmin.Shared;

public partial class EmailLogLijst
{
    [Inject] private EmailApiClient Api { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<EmailLogDto> Items { get; set; } = Array.Empty<EmailLogDto>();

    private string _zoek = "";
    private int? _openId;
    private bool _laden;
    private string? _fout;
    private EmailLogDetailDto? _detail;

    // Een andere lijst (filter, vernieuwen, clubwissel) zonder de geopende regel sluit de details.
    protected override void OnParametersSet()
    {
        if (_openId is { } id && !Items.Any(i => i.Id == id))
            Sluit();
    }

    private void Sluit()
    {
        _openId = null;
        _detail = null;
        _fout = null;
        _laden = false;
    }

    private async Task WisselDetailAsync(int id)
    {
        if (_openId == id)
        {
            Sluit();
            return;
        }

        Sluit();
        _openId = id;
        _laden = true;

        var r = await Api.GetEmailLogDetailAsync(id);
        // Gebruiker kan intussen een andere regel hebben geopend: alleen het laatste antwoord telt.
        if (_openId != id) return;

        if (r is { Success: true, Data: not null }) _detail = r.Data;
        else _fout = r.ErrorMessage ?? "De details konden niet worden opgehaald.";
        _laden = false;
    }
}
