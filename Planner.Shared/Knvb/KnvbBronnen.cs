namespace Planner.Shared.Knvb;

/// <summary>Eén bron voor een regel: document, vindplaats en de waarde die die bron geeft.</summary>
public sealed record KnvbBron(string Document, string Vindplaats, string Waarde);

/// <summary>Een regel met zijn bronnen als gegevens, zodat een tegenspraak tussen bronnen zichtbaar blijft.</summary>
public sealed record KnvbRegel(string Id, string Omschrijving, IReadOnlyList<KnvbBron> Bronnen);

/// <summary>De bronnen van de regels voor seizoen 2026/2027.</summary>
internal static class KnvbBronnen2026
{
    public const string HandboekNaam = "KNVB Handboek competitie veldvoetbal 2026/'27";
    public const string AssistNaam = "KNVB Assist, verplaatsen van wedstrijden";
    public const string HandboekVindplaats = "§2.8, blz. 49-51";
    public const string AssistVindplaats = "pagina Verplaatsen van wedstrijden";

    private static KnvbBron Handboek(string waarde) => new(HandboekNaam, HandboekVindplaats, waarde);

    private static KnvbBron Assist(string waarde) => new(AssistNaam, AssistVindplaats, waarde);

    public static readonly IReadOnlyList<KnvbRegel> Regels =
    [
        new("A-jeugd-najaar", "Jeugd divisies en hoofdklasse: uiterste datum najaarsreeks",
            [Handboek("12 december 2026"), Assist("13 december 2026")]),
        new("A-jeugd-voorjaar", "Jeugd divisies en hoofdklasse: uiterste datum voorjaarsreeks",
            [Handboek("15 mei 2027"), Assist("16 mei 2027")]),
        new("A-mannen-standaard", "Standaardteams mannen (2e divisie t/m 5e klasse): vóór de eerstkomende speelronde",
            [Handboek("vóór de eerstkomende speelronde"), Assist("wedstrijden oorspronkelijk na 1 mei (vanaf 2 mei) niet naar een latere datum (tegenspraak: handboek noemt geen grens, dus Onbekend)")]),
        new("A-reserve-o23-vrouwen", "Reserve hoofdklasse t/m reserve 2e klasse, O23-divisie, vrouwen top/hoofd/1e klasse: twee weken; 2e klasse vrouwen: drie weken; vanaf 1 mei niet naar later",
            [Handboek("14 dagen (vrouwen 2e klasse: 21 dagen); wedstrijd van 1 mei of later gaat niet naar later")]),
        new("A-laatste-speeldag", "De laatste competitiespeeldag verplaatst niet",
            [Handboek("laatste wedstrijddag niet verplaatsbaar"), Assist("laatste twee speeldagen niet verplaatsbaar (tegenspraak voor de een-na-laatste speeldag: Onbekend)")]),
        new("A-drie-dagen", "Verplaatsing categorie A uiterlijk drie dagen voor aanvang doorgegeven; beide clubs akkoord; KNVB kan afwijzen",
            [Handboek("3 dagen voor aanvang"), Assist("3 dagen voor aanvang")]),
        new("A-inhalen", "Afgelaste competitiewedstrijd categorie A: de KNVB plant opnieuw in",
            [Handboek("KNVB plant afgelaste wedstrijden categorie A opnieuw in")]),
        new("B-senioren-najaar", "Senioren categorie B, vastgesteld 21 september t/m 31 december: vóór 31 januari",
            [Handboek("vóór 31 januari"), Assist("uiterlijk 31 januari")]),
        new("B-senioren-voorjaar", "Senioren categorie B, vastgesteld 1 januari t/m 1 juni: gespeeld vóór 21 juni",
            [Handboek("vóór 21 juni")]),
        new("B-vrouwen-3e-klasse", "Vrouwen 3e klasse, vastgesteld 1 januari t/m 1 mei: uiterlijk 9 mei",
            [Handboek("punt 7: tot en met 9 mei; punt 8: wedstrijd van 1 mei of later niet naar later (tegenspraak binnen het handboek voor 1 mei: Onbekend)"),
                Assist("niet naar later na 1 mei, uiterlijk 9 mei")]),
        new("B-pupillen", "Pupillen: vóór de start van de volgende fase", [Handboek("vóór de volgende fase")]),
        new("B-junioren-meiden", "Junioren en meiden: uiterlijk het eerste inhaalweekend na de fase",
            [Handboek("eerste inhaalweekend na de fase")]),
        new("B-voor-oorspronkelijke-datum", "Categorie B: afspraak vóór de oorspronkelijke datum; binnen acht dagen ook KNVB",
            [Handboek("afspraak vóór de oorspronkelijke datum; binnen 8 dagen met goedvinden KNVB"), Assist("binnen 8 dagen met goedvinden KNVB")]),
        new("B-inhalen", "Afgelaste wedstrijd categorie B: clubs spreken af en melden bij de KNVB (aanname: dezelfde uiterste datums, geen aparte termijn in de bron)",
            [Handboek("geen aparte termijn genoemd")]),
        new("Beker", "Beker: nieuwe datum vóór de bekerronde, KNVB-goedkeuring nodig",
            [Handboek("vóór de bekerronde; goedkeuring KNVB")]),
        new("Snipperdag", "Snipperdag: categorie B, één per team per seizoen, aanvraag uiterlijk dinsdag 23.59 uur voor de wedstrijdweek",
            [Handboek("tot en met het eerste volledige weekend van maart (6/7 maart 2027)")]),
        new("Aanvangstijd", "Aanvangstijd eenzijdig te wijzigen tot acht dagen voor de wedstrijd, met uitzonderingen in categorie A",
            [Handboek("8 dagen voor aanvang"), Assist("8 dagen voor aanvang")])
    ];
}
