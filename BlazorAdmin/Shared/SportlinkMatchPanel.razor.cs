using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;

namespace BlazorAdmin.Shared;

/// <summary>
/// Code-behind van <c>SportlinkMatchPanel.razor</c> (#1122): laadt de Sportlink-gegevens van één
/// wedstrijd (lazy, pas als de rij is uitgeklapt) en voert de vier mutaties uit. Elke mutatie is
/// dezelfde drie regels: status starten → API aanroepen → <see cref="SportlinkActieStatus.Verwerk"/>;
/// de teksten per actie zijn het enige verschil.
/// </summary>
public partial class SportlinkMatchPanel
{
    [Inject] private SportlinkApiClient Api { get; set; } = default!;

    [Parameter] public string? PlanningDatum { get; set; }
    [Parameter] public EventCallback OnPlanningVerouderd { get; set; }

    /// <summary>Onze eigen wedstrijdcode (his.matches) — de server resolvet daaruit het PublicMatchId.</summary>
    [Parameter, EditorRequired] public long WedstrijdCode { get; set; }
    /// <summary>Ververs de bezetting na een echte veldwijziging; een simulatie verandert niets.</summary>
    [Parameter] public EventCallback OnVeldGewijzigd { get; set; }

    private SportlinkMatchInfoDto? _info;
    private string? _laadFout;

    private readonly SportlinkActieStatus _kleedkamers = new();
    private string? _kleedkamerThuis, _kleedkamerUit, _kleedkamerOfficial;

    private readonly SportlinkActieStatus _veld = new();
    private string? _veldFieldId, _veldFieldSize;
    // #1339: dropdown-keuze op onze eigen veldnaam — vult FieldId/FieldSize hierboven met een
    // VOORSTEL (SportlinkFieldIdBuilder, Planner.Shared); de tekstvelden blijven bewerkbaar, de
    // beheerder controleert/overschrijft vóór het klikken op "Veld wijzigen".
    private int? _veldGekozenVeldNummer;
    private string? _veldGekozenSubpositie;

    private readonly SportlinkActieStatus _officials = new();
    private string? _officialScheidsrechter, _officialAr1, _officialAr2;

    private readonly SportlinkActieStatus _wijziging = new();
    private string? _wijzigingDatum, _wijzigingTijd, _wijzigingFacilityId, _wijzigingToelichting;
    private List<string>? _wijzigingValidatieMeldingen;

    // #1320: eigenaar-gestuurde productieproef met trace van validatie en bevestiging.
    // _wijzigingBevestigingGevraagd is de "afzonderlijke handmatige startactie" uit de
    // acceptatiecriteria — de eerste klik toont alleen de waarschuwing, pas de tweede klik
    // verstuurt de echte PUT.
    private bool _wijzigingBevestigingGevraagd;
    private SportlinkMatchWijzigingsverzoekTraceDto? _wijzigingTrace;
    private string? _wijzigingNotitie;
    private readonly SportlinkActieStatus _wijzigingNotitieStatus = new();

    private string Code => WedstrijdCode.ToString();

    protected override async Task OnInitializedAsync()
    {
        var result = await Api.GetSportlinkMatchInfoAsync(Code);
        if (result.Success)
        {
            _info = result.Data;
            // #1339: prefill met de huidige waarde in plaats van de velden leeg te laten — de
            // beheerder kan ze hierna nog steeds vrij overschrijven of via de dropdowns hieronder
            // een ander veld kiezen.
            _veldFieldId = _info?.FieldId;
            _veldFieldSize = _info?.FieldSize;

            // #1340 (VOORSTEL, DPO-vraag nog niet bevestigd — zie docs/SPORTLINK-WEB-EXTENSION.md):
            // prefill met de huidige relatiecode i.p.v. de velden leeg te laten. De server heeft ze
            // al genuld als de rol geen ScheidsrechterFeatureToegestaan heeft (SportlinkRolFeature.
            // VoegToestemmingenToe), dus hier is geen extra gate nodig — net als bij #1339's
            // FieldId/FieldSize hierboven blijven de velden vrij overschrijfbaar.
            _officialScheidsrechter = _info?.ScheidsrechterRelatieCode;
            _officialAr1 = _info?.Ar1RelatieCode;
            _officialAr2 = _info?.Ar2RelatieCode;
        }
        else _laadFout = result.ErrorMessage ?? "Onbekende fout bij ophalen Sportlink-gegevens.";
    }

    /// <summary>#1339: veld-dropdown gewijzigd — vult FieldId met het server-berekende voorstel
    /// (<c>SportlinkFieldIdBuilder.BouwVoorstelFieldId</c>) voor het gekozen veldnummer. Blijft
    /// bewerkbaar; dit is een voorstel, geen bevestigde waarde (zie SportlinkFieldIdBuilder-doc).</summary>
    private void OnVeldGekozen(ChangeEventArgs e)
    {
        if (int.TryParse(e.Value?.ToString(), out var veldNummer))
        {
            _veldGekozenVeldNummer = veldNummer;
            var optie = _info?.VeldOpties?.FirstOrDefault(v => v.VeldNummer == veldNummer);
            if (!string.IsNullOrWhiteSpace(optie?.VoorstelFieldId))
                _veldFieldId = optie.VoorstelFieldId;
        }
        else
        {
            _veldGekozenVeldNummer = null;
        }
    }

    /// <summary>#1339: subpositie-dropdown gewijzigd — vult FieldSize met het server-berekende
    /// voorstel (<c>SportlinkFieldIdBuilder.BouwVoorstelFieldSize</c>).</summary>
    private void OnSubpositieGekozen(ChangeEventArgs e)
    {
        var gekozen = e.Value?.ToString();
        _veldGekozenSubpositie = string.IsNullOrEmpty(gekozen) ? null : gekozen;
        var optie = _info?.SubpositieOpties?.FirstOrDefault(s => (s.Subpositie ?? "") == (gekozen ?? ""));
        if (optie != null) _veldFieldSize = optie.VoorstelFieldSize;
    }

    private async Task SaveDressingRoomsAsync()
    {
        _kleedkamers.Start();
        try
        {
            var r = await SportlinkActieStatus.ControleerPlanningAsync(Api.PutSportlinkDressingRoomsAsync(Code, _kleedkamerThuis, _kleedkamerUit, _kleedkamerOfficial, planningDatum: PlanningDatum), OnPlanningVerouderd);
            _kleedkamers.Verwerk(r.Success, r.ErrorMessage, r.Data, "Kleedkamers toegewezen in Sportlink Club.", "Sportlink heeft de wijziging afgewezen");
        }
        finally { _kleedkamers.Klaar(); }
    }

    private async Task SaveFieldAsync()
    {
        _veld.Start();
        try
        {
            var r = await SportlinkActieStatus.ControleerPlanningAsync(Api.PutSportlinkFieldAsync(Code, _veldFieldId, _veldFieldSize, fieldOffset: null, planningDatum: PlanningDatum), OnPlanningVerouderd);
            _veld.Verwerk(r.Success, r.ErrorMessage, r.Data, "Veld gewijzigd in Sportlink Club.", "Sportlink heeft de wijziging afgewezen");
            if (r.Success && r.Data is { IsSuccess: true, IsDryRun: false, IsForcedDryRun: false })
                await OnVeldGewijzigd.InvokeAsync();
        }
        finally { _veld.Klaar(); }
    }

    private async Task SaveOfficialsAsync()
    {
        _officials.Start();
        try
        {
            // Positienamen ONBEVESTIGD (#994) — zie SportlinkOfficialToewijzing.
            var officials = new (string Positie, string? PersoonId)[]
            {
                ("Referee", _officialScheidsrechter), ("AssistantReferee1", _officialAr1), ("AssistantReferee2", _officialAr2),
            }
            .Where(o => !string.IsNullOrWhiteSpace(o.PersoonId))
            .Select(o => (o.Positie, o.PersoonId!))
            .ToList();

            var r = await SportlinkActieStatus.ControleerPlanningAsync(Api.PutSportlinkOfficialsAsync(Code, officials, planningDatum: PlanningDatum), OnPlanningVerouderd);
            _officials.Verwerk(r.Success, r.ErrorMessage, r.Data, "Officials toegewezen in Sportlink Club.", "Sportlink heeft de toewijzing afgewezen");
        }
        finally { _officials.Klaar(); }
    }

    /// <summary>#1320: eerste klik op de knop — toont alleen de waarschuwing, verstuurt niets.
    /// Vult geen enkel veld en start geen Sportlink-aanroep (acceptatiecriterium: geen mutatie bij
    /// laden/wijzigen van invoervelden).</summary>
    private void VraagBevestigingWijziging() => _wijzigingBevestigingGevraagd = true;

    private void AnnuleerBevestigingWijziging() => _wijzigingBevestigingGevraagd = false;

    /// <summary>#1320: de daadwerkelijke, afzonderlijke startactie — pas hier gaat de validatie-PUT
    /// naar Sportlink. Zie <see cref="VraagBevestigingWijziging"/> voor de waarschuwingsstap ervoor.</summary>
    private async Task SaveMatchChangeRequestAsync()
    {
        _wijzigingBevestigingGevraagd = false;
        _wijzigingValidatieMeldingen = null;
        _wijzigingTrace = null;
        _wijzigingNotitie = null;
        _wijzigingNotitieStatus.Wis();
        if (string.IsNullOrWhiteSpace(_wijzigingToelichting))
        {
            _wijziging.Fout("Toelichting is verplicht bij een wijzigingsverzoek.");
            return;
        }

        _wijziging.Start();
        try
        {
            var r = await SportlinkActieStatus.ControleerPlanningAsync(Api.PutSportlinkMatchChangeRequestAsync(Code, _wijzigingDatum, _wijzigingTijd, _wijzigingFacilityId, _wijzigingToelichting, planningDatum: PlanningDatum), OnPlanningVerouderd);
            _wijzigingTrace = r.Data;
            _wijzigingValidatieMeldingen = r.Data?.Resultaat?.Validatie?.ValidationResultMessages;
            _wijziging.Verwerk(r.Success, r.ErrorMessage, r.Data?.Resultaat?.Mutatie, "Validatie uitgevoerd door Sportlink Club.", "Sportlink heeft het wijzigingsverzoek afgewezen");
        }
        finally { _wijziging.Klaar(); }
    }

    /// <summary>#1320: koppelt de testnotitie aan de trace van de zojuist uitgevoerde poging —
    /// alleen mogelijk zolang <see cref="_wijzigingTrace"/> een AuditId heeft (geen audit-service
    /// geregistreerd = geen notitie mogelijk, net zoals elders in dit paneel).</summary>
    private async Task SlaWijzigingNotitieOpAsync()
    {
        if (_wijzigingTrace?.AuditId is not { } auditId) return;

        _wijzigingNotitieStatus.Start();
        try
        {
            var r = await SportlinkActieStatus.ControleerPlanningAsync(Api.PutSportlinkAuditNotitieAsync(auditId, _wijzigingNotitie ?? "", planningDatum: PlanningDatum), OnPlanningVerouderd);
            if (r.Success) _wijzigingNotitieStatus.Info("Notitie opgeslagen bij deze poging.");
            else _wijzigingNotitieStatus.Fout(r.ErrorMessage ?? "Notitie opslaan is mislukt.");
        }
        finally { _wijzigingNotitieStatus.Klaar(); }
    }

    /// <summary>#1320: nullable bool leesbaar tonen in het diagnostiekpaneel — "onbekend" in plaats
    /// van een lege string zolang deze ONBEVESTIGDE velden nooit met een echte respons gevuld zijn.</summary>
    private static string Weergeef(bool? waarde) => waarde is { } b ? b.ToString() : "onbekend";
}
