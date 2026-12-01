namespace Planner.Shared.Teamrooster;

/// <summary>Kalendergegevens voor het geselecteerde clubseizoen. Eén kolom kan door meerdere teams worden gebruikt.</summary>
public sealed class KalenderGridDto
{
    public string? Seizoen { get; set; }
    public List<string> Seizoenen { get; set; } = [];
    public List<KalenderGridTeam> Teams { get; set; } = [];
    public List<KalenderGridKolom> Kolommen { get; set; } = [];
}

public sealed class KalenderGridTeam
{
    public int TeamId { get; set; }
    public string Teamnaam { get; set; } = "";
    public string? Regio { get; set; }
    public string? Spoor { get; set; }
}

public sealed class KalenderGridKolom
{
    public string Regio { get; set; } = "";
    public string? Spoor { get; set; }
    public string Status { get; set; } = "ontbreekt";
    public DateOnly? Startdatum { get; set; }
    public string? PdfUrl { get; set; }
    public List<KalenderGridDag> Dagen { get; set; } = [];
}

public sealed class KalenderGridDag
{
    public DateOnly Datum { get; set; }
    public string Dagtype { get; set; } = "";
    public int? Fase { get; set; }
}
