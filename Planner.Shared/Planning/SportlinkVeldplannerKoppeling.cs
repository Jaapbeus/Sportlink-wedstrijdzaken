using System.Globalization;
using Planner.Shared.Integrations.SportlinkClub;

namespace Planner.Shared.Planning;

/// <summary>De sleutels van een eigen regel waarmee hij aan een Sportlink-blok gekoppeld kan worden (#1915).</summary>
/// <param name="PublicMatchId">Sportlinks sleutel van de wedstrijd, als onze gegevens die (geverifieerd) kennen.</param>
/// <param name="Wedstrijdnummer">Het bondswedstrijdnummer; gelijk aan <see cref="SportlinkVeldplannerBlok.ExternalMatchId"/>.</param>
/// <param name="Veld">Het veld van de eigen regel. Geen sleutel: alleen om binnen één wedstrijdnummer dat vaker voorkomt
/// de juiste regel bij het juiste blok te vinden (#2012).</param>
/// <param name="AanvangsTijd">De aanvangstijd van de eigen regel ("HH:mm"); zelfde rol als <paramref name="Veld"/>.</param>
public readonly record struct EigenSleutel(string? PublicMatchId, long? Wedstrijdnummer, string? Veld = null, string? AanvangsTijd = null);

/// <summary>
/// Koppelt de wedstrijden van onze Planning aan de blokken van de Sportlink-veldplanner (#1563, herschreven in #1915).
/// <para>
/// <b>Uitsluitend op sleutel, nooit op naam.</b> Een teamnaam is geen identiteit: Sportlink gebruikt in de dataservice de
/// sorteernaam van een club en in de veldplanner een kortere, en elke nieuwe afwijking gaf een dubbele regel. De koppeling
/// loopt daarom in rondes die elk beginnen bij een ID dat Sportlink zelf uitgeeft:
/// <list type="number">
/// <item><c>PublicMatchId</c> — gelijk aan de sleutel van het blok;</item>
/// <item>voor wat overbleef: het bondswedstrijdnummer (<c>wedstrijdnummer</c> = <c>ExternalMatchId</c>), als dat nummer
/// aan beide kanten precies één keer voorkomt;</item>
/// <item>komt het nummer vaker voor (#2012), dan binnen dát nummer op veld en aanvangstijd, zie
/// <see cref="KoppelBinnenNummer"/>. Een clubwedstrijd krijgt zijn nummer van de club zelf; een toernooi dat per veld als
/// aparte wedstrijd is ingevoerd draagt vaak op elk veld hetzelfde nummer, en dat blijft zo, hoe vaak er ook gesynchroniseerd wordt.</item>
/// </list>
/// Elk blok koppelt aan hooguit één wedstrijd. Wat niet eenduidig koppelt blijft zichtbaar als afwijking.
/// </para>
/// </summary>
public static class SportlinkVeldplannerKoppeling
{
    /// <returns>Per index in <paramref name="eigen"/> het bijbehorende Sportlink-blok; wedstrijden zonder koppeling
    /// ontbreken (de aanroeper markeert ze als afwijking).</returns>
    public static IReadOnlyDictionary<int, SportlinkVeldplannerBlok> Koppel(
        IReadOnlyList<EigenSleutel> eigen, IReadOnlyList<SportlinkVeldplannerBlok> blokken)
    {
        var resultaat = new Dictionary<int, SportlinkVeldplannerBlok>();
        var gebruikt = new HashSet<int>();

        // Ronde 1: PublicMatchId.
        var perPublicId = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var j = 0; j < blokken.Count; j++)
            if (!string.IsNullOrWhiteSpace(blokken[j].PublicMatchId)) perPublicId[blokken[j].PublicMatchId!] = j;
        for (var i = 0; i < eigen.Count; i++)
        {
            var id = eigen[i].PublicMatchId;
            if (string.IsNullOrWhiteSpace(id) || !perPublicId.TryGetValue(id, out var j) || gebruikt.Contains(j)) continue;
            resultaat[i] = blokken[j];
            gebruikt.Add(j);
        }

        // Ronde 2 en 3: wedstrijdnummer = ExternalMatchId, binnen elk nummer afzonderlijk.
        var eigenPerNummer = eigen.Select((e, i) => (e.Wedstrijdnummer, Index: i))
            .Where(x => x.Wedstrijdnummer != null && !resultaat.ContainsKey(x.Index))
            .GroupBy(x => x.Wedstrijdnummer!.Value).ToDictionary(g => g.Key, g => g.Select(x => x.Index).ToList());
        var blokPerNummer = blokken.Select((b, j) => (b.ExternalMatchId, Index: j))
            .Where(x => x.ExternalMatchId != null && !gebruikt.Contains(x.Index))
            .GroupBy(x => x.ExternalMatchId!.Value).ToDictionary(g => g.Key, g => g.Select(x => x.Index).ToList());
        foreach (var (nummer, eigenIndices) in eigenPerNummer)
        {
            if (!blokPerNummer.TryGetValue(nummer, out var blokIndices)) continue;
            foreach (var (i, j) in KoppelBinnenNummer(eigen, blokken, eigenIndices, blokIndices))
            {
                resultaat[i] = blokken[j];
                gebruikt.Add(j);
            }
        }

        return resultaat;
    }

    /// <summary>
    /// Koppelt de eigen regels en de blokken die hetzelfde wedstrijdnummer dragen. Komt het nummer aan beide kanten één
    /// keer voor, dan is dat de koppeling (ronde 2). Komt het vaker voor (#2012), dan beslissen veld en aanvangstijd, in
    /// deze volgorde en telkens alleen als het kenmerk binnen wat nog over is aan beide kanten precies één keer voorkomt:
    /// <list type="number">
    /// <item>veld én aanvangstijd gelijk — de aftraptijd van het blok (<see cref="SportlinkVeldplannerBlok.AanvangsTijd"/>),
    /// niet het blokbegin, want dat schuift met het inloopdeel naar voren;</item>
    /// <item>alleen het veld gelijk (de tijd in onze kopie kan achterlopen op Sportlink);</item>
    /// <item>blijft er precies één regel en precies één blok over, dan horen die bij elkaar.</item>
    /// </list>
    /// Veld en tijd zijn hier geen sleutel maar een onderscheid bínnen de sleutel; een naam speelt nooit mee. Velden
    /// worden vergeleken zoals de veldresolver dat doet (<see cref="VeldNormalisatie"/>): "veld 1-2" is niet "veld 12".
    /// Is het niet eenduidig, dan koppelt er niets en blijft de afwijking zichtbaar.
    /// </summary>
    private static List<(int Eigen, int Blok)> KoppelBinnenNummer(
        IReadOnlyList<EigenSleutel> eigen, IReadOnlyList<SportlinkVeldplannerBlok> blokken,
        IReadOnlyList<int> eigenIndices, IReadOnlyList<int> blokIndices)
    {
        var paren = new List<(int Eigen, int Blok)>();
        var eigenRest = eigenIndices.ToList();
        var blokRest = blokIndices.ToList();
        if (eigenRest.Count > 1 || blokRest.Count > 1)
        {
            KoppelOpKenmerk(eigenRest, blokRest, paren,
                i => VeldEnTijd(eigen[i].Veld, eigen[i].AanvangsTijd),
                j => VeldEnTijd(blokken[j].Veld, blokken[j].AanvangsTijd ?? blokken[j].StartTijd));
            KoppelOpKenmerk(eigenRest, blokRest, paren, i => VeldKenmerk(eigen[i].Veld), j => VeldKenmerk(blokken[j].Veld));
        }
        if (eigenRest.Count == 1 && blokRest.Count == 1) paren.Add((eigenRest[0], blokRest[0]));
        return paren;
    }

    /// <summary>Koppelt wat hetzelfde kenmerk heeft, als dat kenmerk aan beide kanten precies één keer voorkomt; haalt de paren uit de rest.</summary>
    private static void KoppelOpKenmerk(
        List<int> eigenRest, List<int> blokRest, List<(int Eigen, int Blok)> paren,
        Func<int, string?> eigenKenmerk, Func<int, string?> blokKenmerk)
    {
        var blokPerKenmerk = Eenduidig(blokRest, blokKenmerk);
        foreach (var (kenmerk, i) in Eenduidig(eigenRest, eigenKenmerk))
        {
            if (!blokPerKenmerk.TryGetValue(kenmerk, out var j)) continue;
            paren.Add((i, j));
            eigenRest.Remove(i);
            blokRest.Remove(j);
        }
    }

    /// <summary>Per kenmerk de index, alleen voor kenmerken die precies één keer voorkomen; zonder kenmerk doet een index niet mee.</summary>
    private static Dictionary<string, int> Eenduidig(IReadOnlyList<int> indices, Func<int, string?> kenmerk)
        => indices.Select(i => (Kenmerk: kenmerk(i), Index: i)).Where(x => x.Kenmerk != null)
            .GroupBy(x => x.Kenmerk!, StringComparer.Ordinal).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single().Index, StringComparer.Ordinal);

    private static string? VeldKenmerk(string? veld)
    {
        // Niet de naamnormalisatie hieronder: die gooit spaties en leestekens weg, en dan is "veld 1-2" gelijk aan "veld 12".
        var genormaliseerd = VeldNormalisatie.Normaliseer(veld);
        return genormaliseerd.Length == 0 ? null : genormaliseerd;
    }

    /// <summary>"9:30" en "09:30" zijn dezelfde tijd; zonder veld of zonder leesbare tijd is er geen kenmerk.</summary>
    private static string? VeldEnTijd(string? veld, string? tijd)
    {
        var veldKenmerk = VeldKenmerk(veld);
        if (veldKenmerk == null || !TimeOnly.TryParse(tijd, CultureInfo.InvariantCulture, DateTimeStyles.None, out var moment)) return null;
        return $"{veldKenmerk}|{moment.ToString("HH:mm", CultureInfo.InvariantCulture)}";
    }

    /// <summary>Zijn deze twee ploegnamen dezelfde ploeg, op een extra clubvoorvoegsel na? Alleen voor de weergave van de tegenstander, nooit voor koppelen.</summary>
    internal static bool ZijnZelfdePloeg(string a, string b) => ZelfdeBehalveVoorvoegsel(Woorden(a), Woorden(b));

    /// <summary>
    /// De woorden van de kortste naam moeten het einde van de langste vormen: "v.v. Uit 35+2" past bij "Uit 35+2", maar
    /// "JO13-1" nooit bij "JO13-10". Categorie en teamnummer staan achteraan en moeten dus exact gelijk zijn.
    /// </summary>
    private static bool ZelfdeBehalveVoorvoegsel(IReadOnlyList<string> x, IReadOnlyList<string> y)
    {
        if (x.Count == 0 || y.Count == 0) return false;
        var (kort, lang) = x.Count <= y.Count ? (x, y) : (y, x);
        for (var i = 1; i <= kort.Count; i++)
            if (kort[^i] != lang[^i]) return false;
        return true;
    }

    private static IReadOnlyList<string> Woorden(string tekst)
        => tekst.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Normaliseer).Where(w => w.Length > 0).ToList();

    /// <summary>Alleen letters en cijfers, kleine letters: "Voorbeeld '46 8" en "Voorbeeld 46 8" zijn dezelfde ploeg.</summary>
    public static string Normaliseer(string? tekst)
        => string.Concat((tekst ?? "").Where(char.IsLetterOrDigit)).ToLowerInvariant();
}
