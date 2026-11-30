using System.Globalization;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>Zet het resultaat van de kern om in de JSON-vorm van het endpoint (#2032).</summary>
public static class TeamRoosterResponseMapping
{
    private const string DatumFormaat = "yyyy-MM-dd";
    private const string TijdFormaat = "HH:mm";

    public static TeamRoosterResponse Van(TeamRoosterResultaat r) => new()
    {
        Team = r.Team,
        TeamId = r.TeamId,
        Seizoen = r.Seizoen.Naam,
        SeizoenEinde = Datum(r.Seizoen.TotEnMet),
        Speeldag = SpeeldagInstelling.NaarTekst(r.Speeldag),
        Categorie = r.Categorie == TeamCategorie.A ? "A" : "B",
        CategorieIsStandaard = r.CategorieIsStandaard,
        CategorieBron = r.CategorieBron switch
        {
            CategorieBron.Handmatig => "handmatig",
            CategorieBron.Sportlink => "sportlink",
            _ => "standaard",
        },
        Spoor = r.Spoor,
        Regio = r.Regio,
        Kalenderstatus = r.KalenderStatus switch
        {
            KalenderStatus.AlleenStartdatum => "alleen-startdatum",
            KalenderStatus.Concept => "concept",
            KalenderStatus.Gecontroleerd => "gecontroleerd",
            _ => "ontbreekt",
        },
        GekozenWedstrijd = r.GekozenWedstrijd is null ? null : Wedstrijd(r.GekozenWedstrijd),
        Situatie = r.Situatie switch { Situatie.Inhalen => "inhalen", Situatie.Verplaatsen => "verplaatsen", _ => null },
        Fase = r.Fase?.Fase,
        Reeks = r.Fase?.Reeks,
        WieBeslist = r.WieBeslist is null ? null : Wie(r.WieBeslist.Value),
        Melding = r.Melding,
        Snipperdag = r.Snipperdag is null ? null : Snipperdag(r.Snipperdag),
        AanvangstijdAanwijzing = r.AanvangstijdAanwijzing,
        DekkingBijgewerktOp = r.DekkingBijgewerktOpUtc?.ToUniversalTime(),
        Speeldagen = r.Dagen.Select(Dag).ToList(),
        AfgelastZonderNieuweDatum = r.AfgelastZonderNieuweDatum.Select(Wedstrijd).ToList(),
        Gestaakt = r.Gestaakt.Select(Wedstrijd).ToList(),
        VeldNogTeControleren = r.VeldNogTeControleren.Select(Datum).ToList(),
    };

    private static string Datum(DateOnly d) => d.ToString(DatumFormaat, CultureInfo.InvariantCulture);

    private static string Wie(WieBeslist wie) => wie switch
    {
        WieBeslist.ClubsOnderling => "clubs",
        WieBeslist.Knvb => "knvb",
        _ => "onbekend",
    };

    private static TeamRoosterWedstrijdDto Wedstrijd(RoosterWedstrijd w) => new()
    {
        Wedstrijdcode = w.Wedstrijdcode,
        Datum = Datum(w.Datum),
        AanvangsTijd = w.Aanvang?.ToString(TijdFormaat, CultureInfo.InvariantCulture),
        ThuisUit = w.ThuisUit == ThuisUit.Thuis ? "thuis" : "uit",
        Tegenstander = w.Tegenstander,
        Type = w.Soort switch { WedstrijdSoort.Beker => "beker", WedstrijdSoort.Oefenwedstrijd => "oefenwedstrijd", _ => "competitie" },
        Status = w.Status switch
        {
            WedstrijdStatus.Afgelast => "afgelast",
            WedstrijdStatus.Gestaakt => "gestaakt",
            WedstrijdStatus.Gespeeld => "gespeeld",
            _ => "gepland",
        },
        Competitie = w.Competitie,
        Veld = w.Veld,
        Accommodatie = w.Accommodatie,
        ZelfGepland = w.ZelfGepland,
    };

    private static TeamRoosterDagDto Dag(RoosterDag d) => new()
    {
        Datum = Datum(d.Datum),
        Doordeweeks = d.Doordeweeks,
        Status = d.Status switch { DagStatus.Bezet => "bezet", DagStatus.Vrij => "vrij", _ => "programma-onbekend" },
        StatusReden = d.StatusReden,
        Wedstrijden = d.Wedstrijden.Select(Wedstrijd).ToList(),
        HeeftOefenwedstrijd = d.Oefenwedstrijd is not null,
        Fase = d.Fase,
        Veld = d.Veld is null ? null : Veld(d.Veld),
        Knvb = d.Knvb is null ? null : Knvb(d.Knvb),
        Voorstelbaar = d.Voorstelbaar,
        NietVoorstelbaarReden = d.NietVoorstelbaarReden,
        Rang = d.Rang,
    };

    private static TeamRoosterVeldDto Veld(VeldUitkomst v) => new()
    {
        Oordeel = v.Oordeel switch
        {
            VeldOordeel.Slot => "slot",
            VeldOordeel.Vol => "vol",
            VeldOordeel.Voorlopig => "voorlopig",
            VeldOordeel.Uitwedstrijd => "uitwedstrijd",
            _ => "niet-gecontroleerd",
        },
        VeldNaam = v.Slot?.VeldNaam,
        AanvangsTijd = v.Slot?.Aanvang.ToString(TijdFormaat, CultureInfo.InvariantCulture),
        AfwijkendVanGebruikelijk = v.Slot?.AfwijkendVanGebruikelijk ?? false,
        MogelijkAlsOefenwedstrijdWijkt = v.MogelijkAlsOefenwedstrijdWijkt,
        Reden = v.Reden,
    };

    private static TeamRoosterKnvbDto Knvb(KnvbUitkomst k) => new()
    {
        Oordeel = k.Oordeel switch { DatumOordeel.Past => "past", DatumOordeel.PastNiet => "past-niet", _ => "onbekend" },
        WieBeslist = Wie(k.WieBeslist),
        AkkoordNodig = Akkoord(k.Akkoord),
        UitersteDatum = k.UitersteDatum is { } d ? Datum(d) : null,
        Reden = k.Reden,
        IsInhaaldag = k.IsInhaaldag,
    };

    private static List<string> Akkoord(AkkoordNodig akkoord)
    {
        var lijst = new List<string>();
        if (akkoord.HasFlag(AkkoordNodig.Tegenstander)) lijst.Add("tegenstander");
        if (akkoord.HasFlag(AkkoordNodig.Knvb)) lijst.Add("knvb");
        if (akkoord.HasFlag(AkkoordNodig.ThuisclubVeldEnTijd)) lijst.Add("thuisclub");
        if (akkoord.HasFlag(AkkoordNodig.MeldenBijKnvb)) lijst.Add("melden-bij-knvb");
        return lijst;
    }

    private static TeamRoosterSnipperdagDto Snipperdag(SnipperdagUitkomst s) => new()
    {
        InAanmerking = s.InAanmerking,
        Gebruikt = s.Gebruikt,
        SeizoensGrens = s.SeizoensGrens is { } g ? Datum(g) : null,
        AanvraagDeadline = s.AanvraagDeadline?.ToString(DatumFormaat, CultureInfo.InvariantCulture),
        Melding = s.Melding,
    };
}
