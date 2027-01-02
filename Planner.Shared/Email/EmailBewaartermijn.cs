using System.Globalization;

namespace Planner.Shared.Email;

/// <summary>
/// De ene bewaartermijn van verwerkingsrij en beslissingstrace (#2107): na 30 dagen wordt alles verwijderd.
/// <para>
/// Daarmee verdwijnt ook het geheugen dat een tweede automatisch antwoord tegenhoudt. Daarom verwerkt de
/// pijplijn nooit een bericht dat ouder is dan <see cref="InnameDagen"/>: Graph levert het niet
/// (<see cref="OngelezenFilter"/>) en <see cref="IsTeOud"/> houdt het alsnog tegen.
/// </para>
/// <para>
/// De SQL-opschoning van beide tiers gebruikt hetzelfde getal. De Postgres-variant leest deze constante; de
/// SQL Server-procedure kan dat niet en wordt door een test tegen deze waarde gehouden.
/// </para>
/// </summary>
public static class EmailBewaartermijn
{
    public const int Dagen = 30;

    /// <summary>
    /// Innamegrens: één dag korter dan de bewaartermijn. Een rij leeft minstens <see cref="Dagen"/> dagen na
    /// ontvangst (<c>mta_inserted</c> is nooit eerder dan <c>receivedDateTime</c>) en één verwerkingsrun duurt veel
    /// korter dan een dag. Zo kan de rij van een eerder antwoord niet verdwijnen terwijl het bericht, dat vlak voor
    /// de grens is toegelaten, nog in verwerking is.
    /// </summary>
    public const int InnameDagen = Dagen - 1;

    /// <summary>
    /// Graph-<c>$filter</c> voor de ongelezen berichten. <c>receivedDateTime</c> staat voorop: Graph eist dat de
    /// eigenschap uit <c>$orderby</c> als eerste in het filter voorkomt.
    /// </summary>
    public static string OngelezenFilter(DateTime nuUtc)
        => $"receivedDateTime ge {nuUtc.AddDays(-InnameDagen).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)} and isRead eq false";

    /// <summary>
    /// Is het bericht ouder dan de innamegrens? <see cref="DateTime.MinValue"/> betekent dat Graph geen
    /// ontvangstdatum gaf; het serverfilter heeft dan al gegarandeerd dat het bericht binnen de grens valt.
    /// </summary>
    public static bool IsTeOud(DateTime ontvangstDatumUtc, DateTime nuUtc)
        => ontvangstDatumUtc != DateTime.MinValue && ontvangstDatumUtc < nuUtc.AddDays(-InnameDagen);
}
