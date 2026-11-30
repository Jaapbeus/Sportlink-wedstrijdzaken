using BlazorAdmin.Models;
using Microsoft.JSInterop;

namespace BlazorAdmin.Services;

/// <summary>
/// Uitklap- en deeplink-state voor de Sportlink-kolom in een wedstrijdenlijst (#989/#991, verplaatst
/// bij #1361 zodat zowel Planning als Veld optimalisatie dezelfde state-logica gebruiken in plaats van
/// elk hun eigen kopie). Eén instantie per pagina — geen DI-service, gewoon een <c>new()</c>-veld in de
/// code-behind. Het paneel zelf per wedstrijd is <see cref="Shared.SportlinkMatchPanel"/>.
/// </summary>
public sealed class SportlinkActieKolomState
{
    private readonly HashSet<long> _uitgeklapt = new();
    private readonly Dictionary<long, SportlinkActieStatus> _deeplinks = new();

    public bool IsUitgeklapt(long wedstrijdCode) => _uitgeklapt.Contains(wedstrijdCode);

    public void Toggle(long wedstrijdCode)
    {
        if (!_uitgeklapt.Remove(wedstrijdCode)) _uitgeklapt.Add(wedstrijdCode);
    }

    public SportlinkActieStatus Deeplink(long wedstrijdCode)
        => _deeplinks.TryGetValue(wedstrijdCode, out var s) ? s : _deeplinks[wedstrijdCode] = new SportlinkActieStatus();

    // #989: haalt alleen het PublicMatchId op (lichtgewicht endpoint) en opent meteen een nieuw tabblad.
    public async Task OpenInSportlinkAsync(long wedstrijdCode, SportlinkApiClient api, IJSRuntime js)
    {
        var status = Deeplink(wedstrijdCode);
        status.Start();
        try
        {
            var result = await api.GetSportlinkPublicMatchIdAsync(wedstrijdCode.ToString());
            if (!result.Success || string.IsNullOrWhiteSpace(result.Data?.PublicMatchId))
            {
                status.Fout(result.ErrorMessage ?? "PublicMatchId niet gevonden.");
                return;
            }
            await js.InvokeVoidAsync("blazorHelpers.openInNewTab", OefenwedstrijdFormulierState.SportlinkWedstrijdUrl(result.Data.PublicMatchId));
        }
        finally { status.Klaar(); }
    }

    // #2022: bij een dubbel wedstrijdnummer is er geen opzoekbaar ID; het ID van het gekoppelde veldplanner-blok volstaat. Alleen
    // lezen: er wordt uitsluitend een tabblad geopend, er gaat niets naar Sportlink en het ID komt niet in een schrijfpad.
    public Task OpenInSportlinkMetIdAsync(string publicMatchId, IJSRuntime js)
        => js.InvokeVoidAsync("blazorHelpers.openInNewTab", OefenwedstrijdFormulierState.SportlinkWedstrijdUrl(publicMatchId)).AsTask();
}
