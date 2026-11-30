namespace BlazorAdmin.Models;

// #2032: handgeschreven kopieën van Planner.Shared.Teamrooster.TeamRoosterModellen en de HTTP-vorm van
// GET api/planner/team-schedule?weergave=speeldagen. Datums zijn "yyyy-MM-dd", tijden "HH:mm"; ze blijven tekst
// zodat een afwijkende vorm de hele pagina niet laat falen (parsen gebeurt in TeamroosterTijd).

/// <summary>Antwoord van <c>GET api/planner/team-schedule?weergave=speeldagen</c>.</summary>
public class TeamRoosterResponse
{
    public string? Team { get; set; }
    public int? TeamId { get; set; }
    public string? Seizoen { get; set; }
    public string? SeizoenEinde { get; set; }
    public string? Speeldag { get; set; }
    public string? Categorie { get; set; }
    public bool CategorieIsStandaard { get; set; }

    /// <summary>standaard | sportlink | handmatig.</summary>
    public string? CategorieBron { get; set; }
    public string? Spoor { get; set; }
    public string? Regio { get; set; }

    /// <summary>ontbreekt | alleen-startdatum | concept | gecontroleerd.</summary>
    public string? Kalenderstatus { get; set; }

    public TeamRoosterWedstrijdDto? GekozenWedstrijd { get; set; }

    /// <summary>verplaatsen | inhalen | null.</summary>
    public string? Situatie { get; set; }
    public int? Fase { get; set; }
    public string? Reeks { get; set; }

    /// <summary>clubs | knvb | onbekend | null.</summary>
    public string? WieBeslist { get; set; }
    public string? Melding { get; set; }
    public TeamRoosterSnipperdagDto? Snipperdag { get; set; }
    public string? AanvangstijdAanwijzing { get; set; }
    public DateTimeOffset? DekkingBijgewerktOp { get; set; }
    public List<TeamRoosterDagDto> Speeldagen { get; set; } = new();
    public List<TeamRoosterWedstrijdDto> AfgelastZonderNieuweDatum { get; set; } = new();
    public List<TeamRoosterWedstrijdDto> Gestaakt { get; set; } = new();
    public List<string> VeldNogTeControleren { get; set; } = new();
}

public class TeamRoosterWedstrijdDto
{
    public long? Wedstrijdcode { get; set; }
    public string? Datum { get; set; }
    public string? AanvangsTijd { get; set; }

    /// <summary>thuis | uit.</summary>
    public string? ThuisUit { get; set; }
    public string? Tegenstander { get; set; }

    /// <summary>competitie | beker | oefenwedstrijd.</summary>
    public string? Type { get; set; }

    /// <summary>gepland | afgelast | gestaakt | gespeeld.</summary>
    public string? Status { get; set; }
    public string? Competitie { get; set; }
    public string? Veld { get; set; }
    public string? Accommodatie { get; set; }
    public bool ZelfGepland { get; set; }
}

public class TeamRoosterDagDto
{
    public string? Datum { get; set; }
    public bool Doordeweeks { get; set; }

    /// <summary>bezet | vrij | programma-onbekend.</summary>
    public string? Status { get; set; }
    public string? StatusReden { get; set; }
    public List<TeamRoosterWedstrijdDto> Wedstrijden { get; set; } = new();
    public bool HeeftOefenwedstrijd { get; set; }
    public int? Fase { get; set; }
    public TeamRoosterVeldDto? Veld { get; set; }
    public TeamRoosterKnvbDto? Knvb { get; set; }
    public bool Voorstelbaar { get; set; }
    public string? NietVoorstelbaarReden { get; set; }
    public int? Rang { get; set; }
}

public class TeamRoosterVeldDto
{
    /// <summary>niet-gecontroleerd | slot | vol | voorlopig | uitwedstrijd.</summary>
    public string? Oordeel { get; set; }
    public string? VeldNaam { get; set; }
    public string? AanvangsTijd { get; set; }
    public bool AfwijkendVanGebruikelijk { get; set; }
    public bool MogelijkAlsOefenwedstrijdWijkt { get; set; }
    public string? Reden { get; set; }
}

public class TeamRoosterKnvbDto
{
    /// <summary>past | past-niet | onbekend.</summary>
    public string? Oordeel { get; set; }
    public string? WieBeslist { get; set; }

    /// <summary>tegenstander | knvb | thuisclub | melden-bij-knvb.</summary>
    public List<string> AkkoordNodig { get; set; } = new();
    public string? UitersteDatum { get; set; }
    public string? Reden { get; set; }
    public bool IsInhaaldag { get; set; }
}

public class TeamRoosterSnipperdagDto
{
    public bool InAanmerking { get; set; }
    public bool Gebruikt { get; set; }
    public string? SeizoensGrens { get; set; }
    public string? AanvraagDeadline { get; set; }
    public string? Melding { get; set; }
}

/// <summary>Eén rij van <c>GET api/beheer/teams/kenmerken</c>: categorie en snipperdagvlag per team.</summary>
public class TeamKenmerkDto
{
    public int TeamId { get; set; }
    public string Teamnaam { get; set; } = "";
    public string? LeeftijdsCategorie { get; set; }

    /// <summary>A | B | null (null telt als B, standaard).</summary>
    public string? Categorie { get; set; }
    public bool SnipperdagGebruikt { get; set; }
}
