using FunctionApp.Postgres.Planner.Repositories;
using Microsoft.Extensions.Logging;
using Planner.Shared.Sync;

namespace FunctionApp.Postgres.Sync;

internal static partial class PostgresSyncPipeline
{
    /// <summary>
    /// Haalt het speelschema van de seniorenpoules op (#2045) nadat <c>his.teams</c> is gemerged. De keuzes en het
    /// foutgedrag staan in <see cref="PouleSpeelschemaSync"/>: een mislukte poule is een waarschuwing zonder poulecode
    /// en breekt de sync niet af, en ook een fout in deze afgeleide stap laat de geslaagde run niet alsnog falen.
    /// Uitgaand verkeer valt onder dezelfde <c>EgressGuard</c>-poort als de rest van de sync (zie de aanroepers van
    /// <see cref="RunSyncAsync"/>). De stap is begrensd door het runbudget
    /// (<see cref="PouleSpeelschemaSync.StandaardReserve"/>): is de looptijd op, dan worden poules overgeslagen en gaan
    /// reconciliatie en eindstatus gewoon door. <paramref name="haalIndeling"/> vervangt in tests de HTTP-aanroep.
    /// </summary>
    internal static async Task<PouleSyncUitkomst> HaalPouleSpeelschemasOpAsync(
        string connectionString, string sportlinkApiUrl, string sportlinkClientId, string clubCode,
        HerhaalBudget budget, ILogger log, Func<long, Task<string>>? haalIndeling = null)
    {
        try
        {
            var poulecodes = PouleSpeelschemaSync.SeniorenPoulecodes(
                await PouleSpeelschemaRepository.LeesTeamrijenAsync(connectionString, clubCode));
            return await PouleSpeelschemaSync.HaalOpAsync(
                poulecodes,
                haalIndeling is null
                    ? (poulecode, ct) => HaalPouleIndelingAsync(sportlinkApiUrl, sportlinkClientId, poulecode, budget, log, ct: ct)
                    : (poulecode, _) => haalIndeling(poulecode),
                (poulecode, samenvatting) => PouleSpeelschemaRepository.BewaarAsync(connectionString, clubCode, poulecode, samenvatting),
                log, budget);
        }
        catch (Exception ex) when (PouleSpeelschemaSync.IsMislukteAanroep(ex))
        {
            log.LogWarning("POULES - speelschema niet bijgewerkt ({ErrorType}); de sync gaat door", ex.GetType().Name);
            return new PouleSyncUitkomst(0, 0);
        }
    }
}
