using Npgsql;

namespace LivinParis.Api.Endpoints;

/// <summary>Contrat de santé attendu par scripts/smoke.sh : /healthz, /readyz, /version.</summary>
public static class HealthEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/healthz", Health);
        app.MapGet("/readyz", () => Results.StatusCode(503));
        app.MapGet("/version", Version);
    }

    private static IResult Health() => Results.Ok(new { status = "ok" });

    private static async Task<IResult> Ready(NpgsqlDataSource db, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            await using var conn = await db.OpenConnectionAsync(cts.Token);
            await using var cmd = new NpgsqlCommand("SELECT 1", conn);
            await cmd.ExecuteScalarAsync(cts.Token);
            return Results.Ok(new { status = "ready" });
        }
        catch (Exception)
        {
            // 503 attendu tant que PostgreSQL n'est pas joignable (TD2) : réponse HTTP, pas un crash.
            return Results.Json(new { status = "not_ready" }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static IResult Version(BuildInfo info) => Results.Ok(new
    {
        application = info.Application,
        version = info.Version,
        git_sha = info.GitSha,
        environment = info.Environment,
    });
}
