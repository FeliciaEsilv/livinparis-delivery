using Npgsql;

namespace LivinParis.Api.Endpoints;

public sealed record PlatCreate(string? Nom, decimal? Prix, int? NbPlatsDispo, int? IdUtilisateur, string? Nationalite);

public static class PlatsEndpoints
{
    private const string Cols = "id_plat, nom, prix, nb_plats_dispo, id_utilisateur, nationalite, situation";

    public static void Map(WebApplication app)
    {
        app.MapGet("/api/plats", List);
        app.MapGet("/api/plats/{id:int}", Get);
        app.MapPost("/api/plats", Create);
        app.MapDelete("/api/plats/{id:int}", Deactivate);
    }

    private static async Task<IResult> List(NpgsqlDataSource db, string? nationalite)
    {
        var rows = await Db.RowsAsync(db,
            $"SELECT {Cols} FROM plats WHERE lower(situation) = 'actif' " +
            "AND (@nat IS NULL OR lower(nationalite) = lower(@nat)) ORDER BY id_plat",
            new { nat = nationalite });
        return Results.Ok(rows);
    }

    private static async Task<IResult> Get(NpgsqlDataSource db, int id)
    {
        var rows = await Db.RowsAsync(db, $"SELECT {Cols} FROM plats WHERE id_plat = @id", new { id });
        return rows.Count == 0 ? Results.NotFound(new { error = "plat introuvable" }) : Results.Ok(rows[0]);
    }

    private static async Task<IResult> Create(NpgsqlDataSource db, PlatCreate b)
    {
        if (string.IsNullOrWhiteSpace(b.Nom) || b.Nom.Length > 100) return Results.BadRequest(new { error = "nom requis (100 caractères max)" });
        if (b.Prix is null or <= 0) return Results.BadRequest(new { error = "prix > 0 requis" });
        if (b.NbPlatsDispo is null or < 0) return Results.BadRequest(new { error = "nb_plats_dispo >= 0 requis" });
        if (b.IdUtilisateur is null) return Results.BadRequest(new { error = "id_utilisateur (cuisinier) requis" });
        if (string.IsNullOrWhiteSpace(b.Nationalite) || b.Nationalite.Length > 50) return Results.BadRequest(new { error = "nationalite requise (50 caractères max)" });

        try
        {
            var rows = await Db.RowsAsync(db,
                "INSERT INTO plats (nom, prix, nb_plats_dispo, id_utilisateur, nationalite) " +
                $"VALUES (@nom, @prix, @nb, @cuisinier, @nat) RETURNING {Cols}",
                new { nom = b.Nom.Trim(), prix = b.Prix.Value, nb = b.NbPlatsDispo.Value, cuisinier = b.IdUtilisateur.Value, nat = b.Nationalite.Trim() });
            return Results.Created($"/api/plats/{rows[0]["id_plat"]}", rows[0]);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Results.BadRequest(new { error = "id_utilisateur n'est pas un cuisinier existant" });
        }
    }

    // Comme dans ton application d'origine : on désactive, on ne supprime pas physiquement.
    private static async Task<IResult> Deactivate(NpgsqlDataSource db, int id)
    {
        int n = await Db.ExecAsync(db, "UPDATE plats SET situation = 'Inactif' WHERE id_plat = @id", new { id });
        return n == 0 ? Results.NotFound(new { error = "plat introuvable" }) : Results.NoContent();
    }
}
