using System;
using System.Collections.Generic;

namespace Planner.Shared.Teamrooster;

// Antwoord van GET api/planner/team-schedule?weergave=speeldagen (#2032): één bron van waarheid voor de server
// (Planner.Endpoints) én de browser (BlazorAdmin koppelt dit bestand als bronbestand, alleen BCL). Gewone klassen;
// de host serialiseert ze met System.Text.Json in camelCase. Datums zijn "yyyy-MM-dd", tijden "HH:mm"; enums zijn
// tekst, zodat een afwijkende vorm de hele pagina niet laat falen (parsen gebeurt in TeamroosterTijd).

public sealed class TeamRoosterResponse
{
    public string? Team { get; set; }
    public int? TeamId { get; set; }
    public string? Seizoen { get; set; }
    public string? SeizoenEinde { get; set; }

    /// <summary>zaterdag | zondag.</summary>
    public string? Speeldag { get; set; }

    /// <summary>A | B.</summary>
    public string? Categorie { get; set; }
    public bool CategorieIsStandaard { get; set; }

    /// <summary>standaard | handmatig | sportlink | knvb. Standaard B is een terugval bij ontbrekend bewijs.</summary>
    public string? CategorieBron { get; set; }

    /// <summary>
    /// Alleen een hint: de competitienaam in Sportlink draagt de markering "A-cat" terwijl de categorie niet handmatig
    /// is ingesteld. Verandert de beoordeling niet; de pagina toont het zodat de beheerder de categorie kan zetten.
    /// </summary>
    public bool SportlinkMeldtCategorieA { get; set; }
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
    public List<TeamRoosterDagDto> Speeldagen { get; set; } = [];

    /// <summary>
    /// Alle wedstrijden die als te verzetten wedstrijd gekozen kunnen worden: geplande toekomstige wedstrijden op elke
    /// weekdag (ook buiten de vaste speeldag) en afgelaste wedstrijden zonder nieuwe datum, op datum gesorteerd.
    /// </summary>
    public List<TeamRoosterWedstrijdDto> KiesbareWedstrijden { get; set; } = [];
    public List<TeamRoosterWedstrijdDto> AfgelastZonderNieuweDatum { get; set; } = [];
    public List<TeamRoosterWedstrijdDto> Gestaakt { get; set; } = [];
    public List<string> VeldNogTeControleren { get; set; } = [];
}

public sealed class TeamRoosterWedstrijdDto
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

public sealed class TeamRoosterDagDto
{
    public string? Datum { get; set; }
    public bool Doordeweeks { get; set; }

    /// <summary>bezet | vrij | programma-onbekend.</summary>
    public string? Status { get; set; }
    public string? StatusReden { get; set; }
    public List<TeamRoosterWedstrijdDto> Wedstrijden { get; set; } = [];
    public bool HeeftOefenwedstrijd { get; set; }
    public int? Fase { get; set; }
    public TeamRoosterVeldDto? Veld { get; set; }
    public TeamRoosterKnvbDto? Knvb { get; set; }
    public bool Voorstelbaar { get; set; }
    public string? NietVoorstelbaarReden { get; set; }
    public int? Rang { get; set; }
}

public sealed class TeamRoosterVeldDto
{
    /// <summary>niet-gecontroleerd | slot | vol | voorlopig | uitwedstrijd.</summary>
    public string? Oordeel { get; set; }
    public string? VeldNaam { get; set; }
    public string? AanvangsTijd { get; set; }
    public bool AfwijkendVanGebruikelijk { get; set; }
    public bool MogelijkAlsOefenwedstrijdWijkt { get; set; }
    public string? Reden { get; set; }
}

public sealed class TeamRoosterKnvbDto
{
    /// <summary>past | past-niet | onbekend.</summary>
    public string? Oordeel { get; set; }

    /// <summary>clubs | knvb | onbekend.</summary>
    public string? WieBeslist { get; set; }

    /// <summary>tegenstander | knvb | thuisclub | melden-bij-knvb.</summary>
    public List<string> AkkoordNodig { get; set; } = [];
    public string? UitersteDatum { get; set; }
    public string? Reden { get; set; }
    public bool IsInhaaldag { get; set; }
}

public sealed class TeamRoosterSnipperdagDto
{
    public bool InAanmerking { get; set; }
    public bool Gebruikt { get; set; }
    public string? SeizoensGrens { get; set; }

    /// <summary>De deadline als datum ("yyyy-MM-dd"); het tijdstip (23.59 uur) staat in de melding.</summary>
    public string? AanvraagDeadline { get; set; }
    public string? Melding { get; set; }
}

/// <summary>Eén rij van <c>GET api/beheer/teams/kenmerken</c>: categorie en snipperdagvlag per team.</summary>
public sealed class TeamKenmerkDto
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? KalenderRegio { get; set; }
    public int TeamId { get; set; }
    public string Teamnaam { get; set; } = "";
    public string? LeeftijdsCategorie { get; set; }

    /// <summary>De opgeslagen handmatige keuze voor het seizoen of de bestaande algemene A/B-keuze.</summary>
    public string? Categorie { get; set; }
    public string? CategorieKeuze { get; set; }
    public string? RegioKeuze { get; set; }
    public string? EffectieveCategorie { get; set; }
    public string? CategorieBron { get; set; }
    public string? EffectieveRegio { get; set; }
    public string? RegioBron { get; set; }
    internal bool ClubZonderFasehistorie { get; set; }
    public bool TeControleren { get; set; }
    public TeamFaseIndelingDto? ActieveIndeling { get; set; }
    public List<TeamFaseIndelingDto> Historie { get; set; } = [];
    public bool SnipperdagGebruikt { get; set; }
}

public sealed class TeamFaseIndelingDto
{
    public string DeelnameSleutel { get; set; } = "";
    public int Versie { get; set; }
    public long? PouleCode { get; set; }
    public string? Competitie { get; set; }
    public string? Klasse { get; set; }
    public string? Poule { get; set; }
    public int? Fase { get; set; }
    public string? Reeks { get; set; }
    public string? Categorie { get; set; }
    public string? CategorieBron { get; set; }
    public string? OrganiserendDistrict { get; set; }
    public string? KalenderRegio { get; set; }
    public string? RegioBron { get; set; }
    public bool Definitief { get; set; }
    public DateOnly? EersteDuel { get; set; }
    public DateOnly? LaatsteDuel { get; set; }
    public long? Wedstrijdcode { get; set; }
    public DateTimeOffset GeldigVanafUtc { get; set; }
    public DateTimeOffset? GeldigTotUtc { get; set; }
    public bool Vervangen { get; set; }
}

public sealed class TeamFaseKeuzeAanvraag
{
    public string? Seizoen { get; set; }
    public string? CategorieKeuze { get; set; }
    public string? Categorie { get; set; }
    public string? RegioKeuze { get; set; }
    public string? KalenderRegio { get; set; }
}

public sealed class TeamKenmerkenOverzicht
{
    public string? Seizoen { get; set; }
    public string? ClubRegio { get; set; }
    public List<string> Seizoenen { get; set; } = [];
    public List<TeamKenmerkDto> Teams { get; set; } = [];
}

public static class KnvbKalenderRegios
{
    public static readonly IReadOnlyList<string> Alle =
        ["West", "Noord", "Oost", "Zuid", "Landelijk", "LandelijkJeugd"];
}
