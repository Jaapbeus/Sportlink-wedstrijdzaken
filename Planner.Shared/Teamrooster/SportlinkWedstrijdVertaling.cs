namespace Planner.Shared.Teamrooster;

/// <summary>
/// Vertaalt de Sportlink-teksten van een wedstrijd naar de typen van het teamrooster (#2032), op één plek voor
/// beide databasetiers. De soortbepaling is gelijk aan <c>DetermineMatchType</c> van het bestaande teamschema.
/// </summary>
public static class SportlinkWedstrijdVertaling
{
    /// <summary>"Afgelast", "Gestaakt" en "Uitgespeeld" (hoofdletterongevoelig, getrimd); al het andere is gepland.</summary>
    public static WedstrijdStatus Status(string? sportlinkStatus)
    {
        var waarde = sportlinkStatus?.Trim();
        if (string.Equals(waarde, "Afgelast", StringComparison.OrdinalIgnoreCase)) return WedstrijdStatus.Afgelast;
        if (string.Equals(waarde, "Gestaakt", StringComparison.OrdinalIgnoreCase)) return WedstrijdStatus.Gestaakt;
        if (string.Equals(waarde, "Uitgespeeld", StringComparison.OrdinalIgnoreCase)) return WedstrijdStatus.Gespeeld;
        return WedstrijdStatus.Gepland;
    }

    /// <summary>Bevat "oefen": oefenwedstrijd; bevat "beker": beker; anders (ook leeg) competitie.</summary>
    public static WedstrijdSoort Soort(string? competitiesoort)
    {
        if (string.IsNullOrWhiteSpace(competitiesoort)) return WedstrijdSoort.Competitie;
        if (competitiesoort.Contains("oefen", StringComparison.OrdinalIgnoreCase)) return WedstrijdSoort.Oefenwedstrijd;
        if (competitiesoort.Contains("beker", StringComparison.OrdinalIgnoreCase)) return WedstrijdSoort.Beker;
        return WedstrijdSoort.Competitie;
    }
}
