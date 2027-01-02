using Npgsql;

namespace FunctionApp.Postgres.Admin;

internal static class RepositoryRijMapper
{
    internal static Dictionary<string, object?> LeesRij(NpgsqlDataReader r)
    {
        var row = new Dictionary<string, object?>();
        for (int i = 0; i < r.FieldCount; i++)
            row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
        return row;
    }

    /// <summary>Alle rijen van het commando.</summary>
    internal static async Task<List<Dictionary<string, object?>>> LeesAlleAsync(NpgsqlCommand cmd)
    {
        await using var r = await cmd.ExecuteReaderAsync();
        var rijen = new List<Dictionary<string, object?>>();
        while (await r.ReadAsync())
            rijen.Add(LeesRij(r));
        return rijen;
    }
}
