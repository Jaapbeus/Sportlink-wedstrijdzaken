using BlazorAdmin.Models;

namespace BlazorAdmin.Services;

/// <summary>Eén regel van het verloop in gewone taal.</summary>
public sealed record VerloopStap(string Fase, string Tekst, string Niveau);

/// <summary>
/// Het operationele verloop van één verwerking in gewone taal (#2107): ontvangen, begrepen als, team, planner,
/// antwoord en eindresultaat. Puur en los te testen. Bevat bewust geen onderwerp, berichttekst of andere vrije
/// tekst uit de mail: die staan in de kopie binnen gemarkeerde blokken.
/// </summary>
public static class EmailVerloop
{
    public const string Ok = "ok";
    public const string LetOp = "let-op";
    public const string Fout = "fout";

    private static readonly string[] TeamStappen =
        ["begeleiding-afzender", "team-herkenning", "tegenstander-herkenning", "team-wissel", "opponent-pad", "opponent-team-herkenning"];

    private static readonly string[] PlannerStappen = ["datum", "tak", "herplan-uitkomst", "speelduur"];

    public static IReadOnlyList<VerloopStap> Bouw(EmailLogDetailDto detail)
    {
        var stappen = detail.Trace?.Trace?.Stappen ?? [];
        return
        [
            Ontvangst(detail),
            Begrip(detail, stappen),
            Samengevat("Team", stappen, TeamStappen, "Geen teamstap vastgelegd"),
            Samengevat("Planner", stappen, PlannerStappen, "Geen plannerstap vastgelegd"),
            Antwoord(detail, stappen),
            Eindresultaat(detail)
        ];
    }

    /// <summary>In de eerste fase afgevallen: geregistreerd, maar nooit verwerkt.</summary>
    public static bool IsAfgevallen(EmailLogDetailDto detail)
        => detail.Status == "BuitenScope" && detail.Pogingen == 0 && !detail.IsBeantwoord;

    private static VerloopStap Ontvangst(EmailLogDetailDto d)
    {
        var tekst = $"Op {EmailWeergave.Lokaal(d.OntvangstDatum)}";
        if (d.IsReplyOpOnsAntwoord == true)
            tekst += d.ReplyOpVerwerkingId is { } vorige
                ? $", als reactie op ons antwoord bij verwerking {vorige}"
                : ", als reactie op ons antwoord";
        return new VerloopStap("Ontvangen", tekst, Ok);
    }

    private static VerloopStap Begrip(EmailLogDetailDto d, IReadOnlyList<TraceStapDto> stappen)
    {
        const string fase = "Begrepen als";
        if (IsAfgevallen(d))
            return new VerloopStap(fase, d.VerzoekType switch
            {
                "AutomatischeAfzender" => "Bericht van een automatische afzender; niet aan de AI aangeboden",
                "UitgeslotenAdres" => "Bericht van een uitgesloten adres; niet aan de AI aangeboden",
                _ => "Buiten scope: geen verzoek dat de e-mailplanner afhandelt"
            }, Ok);

        if (string.IsNullOrWhiteSpace(d.VerzoekType))
            return new VerloopStap(fase, "Nog niet geclassificeerd", LetOp);

        var delen = new List<string> { d.VerzoekType };
        var details = stappen.FirstOrDefault(s => s.Code == TraceActies.Classificatie)?.Details;
        if (details is not null)
            delen.Add($"team genoemd: {Waarde(details, "teamGenoemd")}, tegenstander genoemd: {Waarde(details, "tegenstanderGenoemd")}, "
                + $"aantal datums: {Waarde(details, "aantalDatums")}, tijd genoemd: {Waarde(details, "tijdGenoemd")}");
        if (stappen.FirstOrDefault(s => s.Code == "leermomenten") is { } leren)
            delen.Add(leren.Uitkomst);
        return new VerloopStap(fase, string.Join("; ", delen), Ok);
    }

    private static string Waarde(Dictionary<string, string> details, string sleutel)
        => details.TryGetValue(sleutel, out var waarde) ? waarde : "onbekend";

    private static VerloopStap Samengevat(string fase, IReadOnlyList<TraceStapDto> stappen, string[] codes, string leeg)
    {
        var gevonden = stappen.Where(s => codes.Contains(s.Code)).ToList();
        if (gevonden.Count == 0) return new VerloopStap(fase, leeg, Ok);

        var tekst = string.Join("; ", gevonden.Select(s => s.Details.TryGetValue("datums", out var datums) && datums.Length > 0
            ? $"{s.Titel}: {s.Uitkomst} ({datums})"
            : $"{s.Titel}: {s.Uitkomst}"));
        var niveau = gevonden.Any(s => s.Zekerheid == "Mislukt") ? Fout
            : gevonden.Any(s => s.Zekerheid == "Onzeker") ? LetOp : Ok;
        return new VerloopStap(fase, tekst, niveau);
    }

    private static VerloopStap Antwoord(EmailLogDetailDto d, IReadOnlyList<TraceStapDto> stappen)
    {
        var delen = stappen.Where(s => s.Code is "sjabloon" or "zekerheidspoort")
            .Select(s => $"{s.Titel}: {s.Uitkomst}").ToList();
        var niveau = stappen.Any(s => s.Code == "zekerheidspoort") ? LetOp : Ok;

        if (d.IsBeantwoord || d.Status == "AntwoordVerstuurd")
            delen.Add($"Verstuurd naar {(string.IsNullOrWhiteSpace(d.VerstuurdNaar) ? "(onbekend)" : d.VerstuurdNaar)}");
        else if (d.VerzendPogingOpUtc is not null)
        {
            delen.Add($"Verzendpoging op {EmailWeergave.Lokaal(d.VerzendPogingOpUtc)} zonder bevestiging");
            niveau = LetOp;
        }
        else if (!string.IsNullOrWhiteSpace(d.AntwoordEmail))
            delen.Add("Concept gemaakt, niet naar de afzender verstuurd");
        else
            delen.Add("Geen antwoord gemaakt");

        return new VerloopStap("Antwoord", string.Join("; ", delen), niveau);
    }

    private static VerloopStap Eindresultaat(EmailLogDetailDto d)
    {
        var (tekst, niveau) = d.Status switch
        {
            "AntwoordVerstuurd" => ("Antwoord verstuurd", Ok),
            "Review" => ("Wacht op beoordeling door een mens", LetOp),
            "GeenAntwoordNodig" => ("Afgerond zonder automatisch antwoord (handmatige afhandeling)", Ok),
            "BuitenScope" => ("Niet beantwoord: niet voor de e-mailplanner", Ok),
            "Fout" => ("Mislukt, zie de foutmelding onder Technisch", Fout),
            _ => ($"Nog niet afgerond (status {d.Status ?? "onbekend"})", LetOp)
        };

        var redenen = d.Trace?.Trace?.Oordeel?.Redenen;
        if (redenen is { Count: > 0 })
        {
            tekst += $". Onzeker omdat: {string.Join("; ", redenen)}";
            if (niveau == Ok) niveau = LetOp;
        }
        return new VerloopStap("Eindresultaat", tekst, niveau);
    }
}
