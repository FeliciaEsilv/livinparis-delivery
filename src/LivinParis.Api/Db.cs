using Dapper;
using Npgsql;

namespace LivinParis.Api;

/// <summary>Petits utilitaires d'accès base : toutes les requêtes sont PARAMÉTRÉES (pas de concaténation SQL).</summary>
public static class Db
{
    public static async Task<List<Dictionary<string, object?>>> RowsAsync(
        NpgsqlDataSource db, string sql, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(new CommandDefinition(sql, param, cancellationToken: ct));
        return ToDictionaries(rows);
    }

    public static async Task<T?> ScalarAsync<T>(
        NpgsqlDataSource db, string sql, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<T>(new CommandDefinition(sql, param, cancellationToken: ct));
    }

    public static async Task<int> ExecAsync(
        NpgsqlDataSource db, string sql, object? param = null, CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(sql, param, cancellationToken: ct));
    }

    public static List<Dictionary<string, object?>> ToDictionaries(IEnumerable<dynamic> rows)
    {
        var list = new List<Dictionary<string, object?>>();
        foreach (IDictionary<string, object> row in rows)
        {
            var d = new Dictionary<string, object?>();
            foreach (var kv in row) d[kv.Key] = kv.Value;
            list.Add(d);
        }
        return list;
    }
}
