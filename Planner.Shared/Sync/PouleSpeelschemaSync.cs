using Microsoft.Extensions.Logging;
using Planner.Shared.Knvb;

namespace Planner.Shared.Sync;

/// <summary>Een teamrij uit <c>his.teams</c> zoals de speelschemasync die nodig heeft.</summary>
public sealed record PouleTeamRij(
    long Poulecode, string? Competitiesoort, string? Leeftijdscategorie, string? Competitienaam, string? Klasse);

/// <summary>
/// Hoeveel poules zijn opgehaald, hoeveel niet (een mislukte of onleesbare aanroep) en hoeveel zijn overgeslagen
/// omdat de looptijd van de run (bijna) op was.
/// </summary>
public sealed record PouleSyncUitkomst(int Opgehaald, int Mislukt, int Overgeslagen = 0);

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
    /// andere <see cref="OperationCanceledException"/> blijft een annulering. Ook de eigen tijdsgrens van de poulestap (token of
    /// <see cref="TimeoutException"/>) telt als mislukte poule.
    /// </summary>
    public static bool IsMislukteAanroep(Exception ex)
        => ex is not OperationCanceledException || ex is TaskCanceledException;

    /// <summary>
    /// Looptijd van de run die voor de rest van de sync (reconciliatie, eindstatus) overblijft: de poulestap start geen
    /// aanroep meer als <see cref="HerhaalBudget.ResterendeLooptijd"/> daar niet boven ligt, en begrenst elke aanroep
    /// zodat die er niet voorbij loopt. De budgetdeadline (5 minuten) ligt al ruim onder de <c>functionTimeout</c> van
    /// 10 minuten; deze reserve is extra marge bovenop de laatste aanroep.
    /// </summary>
    public static readonly TimeSpan StandaardReserve = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Kortste zinvolle aanroep: met minder looptijd start de stap geen aanroep meer. Dit voorkomt ook dat een timer die
    /// een fractie te vroeg afgaat nog een aanroep van enkele microseconden toelaat.
    /// </summary>
    public static readonly TimeSpan MinimaleAanroepduur = TimeSpan.FromSeconds(1);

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
    /// Haalt per poulecode de indeling op en bewaart de samenvatting, zonder tijdsbegrenzing (tests en aanroepen zonder
    /// runbudget). <paramref name="haalIndeling"/> geeft de ruwe tekst van <c>/poule-indeling</c> (en gooit bij een
    /// blijvende fout); <paramref name="bewaar"/> schrijft de rij van die poule.
    /// </summary>
    public static Task<PouleSyncUitkomst> HaalOpAsync(
        IReadOnlyList<long> poulecodes, Func<long, Task<string>> haalIndeling,
        Func<long, PouleSamenvatting, Task> bewaar, ILogger log)
        => HaalOpAsync(poulecodes, (poulecode, _) => haalIndeling(poulecode), bewaar, log, null);

    /// <summary>
    /// Als <see cref="HaalOpAsync(IReadOnlyList{long}, Func{long, Task{string}}, Func{long, PouleSamenvatting, Task}, ILogger)"/>,
    /// maar begrensd door het runbudget (#2045): een aanroep start alleen als er na <paramref name="reserve"/> nog
    /// looptijd over is, en duurt hoogstens het minimum van de resterende looptijd min de reserve en
    /// <see cref="HerhaalBudget.PogingLimiet"/> (token én harde wachtgrens, ook voor een aanroep die het token negeert).
    /// Is de tijd op, dan worden de resterende poules overgeslagen en geteld, met één waarschuwing zonder poulecodes.
    /// Zonder <paramref name="budget"/> geldt geen tijdsgrens.
    /// </summary>
    public static async Task<PouleSyncUitkomst> HaalOpAsync(
        IReadOnlyList<long> poulecodes, Func<long, CancellationToken, Task<string>> haalIndeling,
        Func<long, PouleSamenvatting, Task> bewaar, ILogger log, HerhaalBudget? budget, TimeSpan? reserve = null)
    {
        var marge = reserve ?? StandaardReserve;
        int opgehaald = 0, mislukt = 0, overgeslagen = 0;
        for (var i = 0; i < poulecodes.Count; i++)
        {
            var poulecode = poulecodes[i];
            var limiet = budget is null ? (TimeSpan?)null : Min(budget.ResterendeLooptijd - marge, budget.PogingLimiet);
            if (limiet < MinimaleAanroepduur)
            {
                overgeslagen = poulecodes.Count - i;
                break;
            }

            try
            {
                var samenvatting = PouleSpeelschema.Samenvat(await HaalBegrensdAsync(haalIndeling, poulecode, limiet, budget));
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

        if (overgeslagen > 0)
            log.LogWarning("POULES - looptijd van de sync bijna op: {Overgeslagen} van {Totaal} poules overgeslagen; de sync gaat door", overgeslagen, poulecodes.Count);
        if (mislukt > 0)
            log.LogWarning("POULES - speelschema van {Mislukt} van {Totaal} poules niet bijgewerkt; de sync gaat door", mislukt, poulecodes.Count);
        else if (opgehaald > 0)
            log.LogInformation("POULES - speelschema van {Aantal} poules bijgewerkt", opgehaald);
        return new PouleSyncUitkomst(opgehaald, mislukt, overgeslagen);
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    private static async Task<string> HaalBegrensdAsync(
        Func<long, CancellationToken, Task<string>> haalIndeling, long poulecode, TimeSpan? limiet, HerhaalBudget? budget)
    {
        if (limiet is null || budget is null)
            return await haalIndeling(poulecode, CancellationToken.None);

        using var cts = new CancellationTokenSource(limiet.Value, budget.Klok);
        try
        {
            return await haalIndeling(poulecode, cts.Token).WaitAsync(limiet.Value, budget.Klok);
        }
        catch (TimeoutException)
        {
            // De harde wachtgrens kan eerder aflopen dan de annuleringstimer van het token (Codex-review #2048 ronde 2):
            // annuleer dan zelf, zodat de uitgaande aanroep niet doorloopt tot zijn eigen client-time-out.
            cts.Cancel();
            throw;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // De eigen tijdsgrens, ook als de aanroep een gewone OperationCanceledException gooit: een mislukte poule.
            throw new TimeoutException("De tijdsgrens van de poulestap is verstreken.");
        }
    }
}
