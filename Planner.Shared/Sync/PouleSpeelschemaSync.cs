using Microsoft.Extensions.Logging;
using Planner.Shared.Knvb;

namespace Planner.Shared.Sync;

/// <summary>Een teamrij uit <c>his.teams</c> zoals de speelschemasync die nodig heeft.</summary>
public sealed record PouleTeamRij(
    long Poulecode, string? Competitiesoort, string? Leeftijdscategorie, string? Competitienaam, string? Klasse);

/// <summary>Hoeveel poules zijn opgehaald en hoeveel niet (een mislukte of onleesbare aanroep).</summary>
public sealed record PouleSyncUitkomst(int Opgehaald, int Mislukt);

/// <summary>
/// Tier-onafhankelijke kern van het ophalen van het speelschema per seniorenpoule tijdens de Sportlink-sync (#2045).
/// De tier levert alleen de HTTP-aanroep en de opslag; welke poules, het lezen van de respons en het foutgedrag staan
/// hier. Een mislukte aanroep voor één poule is een waarschuwing zonder poulecode of naam (de sync breekt niet af) en
/// laat de opgeslagen rij van die poule ongemoeid; de sleutel is de poulecode, dus een team in een nieuwe poule erft
/// nooit een oude waarde.
/// </summary>
public static class PouleSpeelschemaSync
{
    /// <summary>
    /// Is deze fout een mislukte aanroep (de sync gaat door) of een echte annulering? De HTTP-laag gooit na uitgeputte
    /// herhalingen of budget een <see cref="TaskCanceledException"/> bij een time-out; die telt als mislukte poule. Een
    /// andere <see cref="OperationCanceledException"/> blijft een annulering. De sync kent hier geen CancellationToken.
    /// </summary>
    public static bool IsMislukteAanroep(Exception ex)
        => ex is not OperationCanceledException || ex is TaskCanceledException;

    /// <summary>De poules waarvan de reguliere competitie een seniorencompetitie is, elk één keer, op volgorde.</summary>
    public static IReadOnlyList<long> SeniorenPoulecodes(IEnumerable<PouleTeamRij> teams)
        => teams
            .Where(t => PouleSpeelschema.IsReguliereCompetitie(t.Competitiesoort)
                && KnvbSporen.IsSenioren(t.Leeftijdscategorie, t.Competitienaam, t.Klasse))
            .Select(t => t.Poulecode)
            .Distinct()
            .Order()
            .ToList();

    /// <summary>
    /// Haalt per poulecode de indeling op en bewaart de samenvatting. <paramref name="haalIndeling"/> geeft de ruwe tekst
    /// van <c>/poule-indeling</c> (en gooit bij een blijvende fout); <paramref name="bewaar"/> schrijft de rij van die poule.
    /// </summary>
    public static async Task<PouleSyncUitkomst> HaalOpAsync(
        IReadOnlyList<long> poulecodes, Func<long, Task<string>> haalIndeling,
        Func<long, PouleSamenvatting, Task> bewaar, ILogger log)
    {
        int opgehaald = 0, mislukt = 0;
        foreach (var poulecode in poulecodes)
        {
            try
            {
                var samenvatting = PouleSpeelschema.Samenvat(await haalIndeling(poulecode));
                if (samenvatting is null)
                {
                    mislukt++;
                    continue;
                }

                await bewaar(poulecode, samenvatting);
                opgehaald++;
            }
            catch (Exception ex) when (IsMislukteAanroep(ex))
            {
                mislukt++;
            }
        }

        if (mislukt > 0)
            log.LogWarning("POULES - speelschema van {Mislukt} van {Totaal} poules niet bijgewerkt; de sync gaat door", mislukt, poulecodes.Count);
        else if (poulecodes.Count > 0)
            log.LogInformation("POULES - speelschema van {Aantal} poules bijgewerkt", opgehaald);
        return new PouleSyncUitkomst(opgehaald, mislukt);
    }
}
