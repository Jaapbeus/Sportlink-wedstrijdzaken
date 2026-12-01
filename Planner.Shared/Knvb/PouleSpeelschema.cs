using System.Globalization;
using System.Text.Json;

namespace Planner.Shared.Knvb;

/// <summary>
/// Wat de Sportlink-dataservice (<c>/poule-indeling</c>) over één poule zegt: het aantal teams en het hoogste
/// <c>speelnummer</c>. <see cref="Speelschema"/> is alleen gevuld voor een bekend schema (12 of 14).
/// </summary>
public sealed record PouleSamenvatting(int AantalTeams, int? HoogsteSpeelnummer)
{
    public int? Speelschema => PouleSpeelschema.NaarSchema(HoogsteSpeelnummer);
}

/// <summary>
/// Leidt het speelschema van een seniorenpoule af uit <c>/poule-indeling</c> (#2045). Regel, nooit raden: het
/// speelschema is het hoogste <c>speelnummer</c> in de poule (live gemeten op 2026-12-01: een poule van 11 teams
/// heeft 12, 12 teams geeft 12, 14 teams geeft 14; kleinere poules van 5, 6 of 8 teams hebben hoogstens 5, 6 of 8).
/// Alleen 12 en 14 hebben een KNVB-kalenderspoor (<c>senioren-a|b-schema12|14</c>); elke andere waarde, een lege
/// respons of een mislukte aanroep geeft geen schema, zodat het oordeel "kalender ontbreekt" blijft.
/// </summary>
public static class PouleSpeelschema
{
    public const string RegulierCompetitiesoort = "regulier";

    /// <summary>12 of 14 blijft staan; elke andere waarde (of null) is geen bekend schema.</summary>
    public static int? NaarSchema(int? hoogsteSpeelnummer) => hoogsteSpeelnummer is 12 or 14 ? hoogsteSpeelnummer : null;

    /// <summary>
    /// Leest de respons van <c>/poule-indeling</c>. Een geldige lijst (ook een lege) geeft een samenvatting; tekst die
    /// geen JSON-lijst is, geeft <c>null</c> (telt als een mislukte aanroep, niet als een lege poule).
    /// <c>speelnummer</c> mag tekst of getal zijn; een onleesbare waarde telt niet mee.
    /// </summary>
    public static PouleSamenvatting? Samenvat(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return null;

            var aantal = 0;
            int? hoogste = null;
            foreach (var team in document.RootElement.EnumerateArray())
            {
                if (team.ValueKind != JsonValueKind.Object)
                    continue;
                aantal++;
                if (SpeelnummerVan(team) is { } nummer && (hoogste is null || nummer > hoogste))
                    hoogste = nummer;
            }

            return new PouleSamenvatting(aantal, hoogste);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int? SpeelnummerVan(JsonElement team)
    {
        if (!team.TryGetProperty("speelnummer", out var waarde))
            return null;
        return waarde.ValueKind switch
        {
            JsonValueKind.Number when waarde.TryGetInt32(out var getal) => getal,
            JsonValueKind.String when int.TryParse(waarde.GetString()?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var getal) => getal,
            _ => null,
        };
    }

    public static bool IsReguliereCompetitie(string? competitiesoort)
        => string.Equals(competitiesoort?.Trim(), RegulierCompetitiesoort, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// De poulecode van de reguliere competitie van een team: uit de teamrijen van Sportlink (<c>/teams</c>) de rijen met
    /// een van de schrijfwijzen van het team en soort "regulier". Precies één poulecode, anders <c>null</c>: bij geen
    /// of meerdere kandidaten wordt niets gekozen.
    /// </summary>
    public static long? KiesPoulecode(
        IEnumerable<(string? Teamnaam, string? Competitiesoort, long? Poulecode)> teamrijen, IEnumerable<string> schrijfwijzen)
    {
        var namen = new HashSet<string>(schrijfwijzen.Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);
        var codes = teamrijen
            .Where(r => r.Poulecode is not null && IsReguliereCompetitie(r.Competitiesoort)
                && r.Teamnaam is not null && namen.Contains(r.Teamnaam.Trim()))
            .Select(r => r.Poulecode!.Value)
            .Distinct()
            .ToList();
        return codes.Count == 1 ? codes[0] : null;
    }
}
