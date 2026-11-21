using Npgsql;

namespace LivinParis.Api.Endpoints;

public sealed record EvalPlatCreate(int? IdPlat, int? IdUtilisateur, decimal? Note, string? Commentaire);
public sealed record EvalLivreurCreate(int? IdUtilisateurCuisinier, int? IdUtilisateurClient, decimal? Note, string? Commentaire);

public static class EvaluationsEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/evaluations/plats", EvaluerPlat);
        app.MapDelete("/api/evaluations/plats/{idPlat:int}/{idClient:int}", SupprimerEvalPlat);
        app.MapPost("/api/evaluations/livreurs", EvaluerLivreur);
        app.MapDelete("/api/evaluations/livreurs/{idCuisinier:int}/{idClient:int}", SupprimerEvalLivreur);
        app.MapGet("/api/evaluations/top-plats", TopPlats);
    }

    private static bool NoteValide(decimal? note, out decimal arrondie)
    {
        arrondie = note is null ? 0m : Math.Round(note.Value, 1);
        return note is not null && arrondie > 0m && arrondie <= 5m;
    }

    private static async Task<IResult> EvaluerPlat(NpgsqlDataSource db, EvalPlatCreate b)
    {
        if (b.IdPlat is null || b.IdUtilisateur is null) return Results.BadRequest(new { error = "id_plat et id_utilisateur requis" });
        if (!NoteValide(b.Note, out var note)) return Results.BadRequest(new { error = "note : 0 < note <= 5" });
        if (b.Commentaire is { Length: > 1000 }) return Results.BadRequest(new { error = "commentaire : 1000 caractères max" });
        try
        {
            await Db.ExecAsync(db,
                "INSERT INTO evaluer (id_plat, id_utilisateur, note, commentaire) VALUES (@p, @c, @n, @t)",
                new { p = b.IdPlat.Value, c = b.IdUtilisateur.Value, n = note, t = b.Commentaire });
            return Results.Created($"/api/evaluations/plats/{b.IdPlat}/{b.IdUtilisateur}", new { id_plat = b.IdPlat, id_utilisateur = b.IdUtilisateur, note });
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Results.Conflict(new { error = "ce client a déjà évalué ce plat" });
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Results.BadRequest(new { error = "plat ou client inexistant" });
        }
    }

    private static async Task<IResult> SupprimerEvalPlat(NpgsqlDataSource db, int idPlat, int idClient)
    {
        int n = await Db.ExecAsync(db, "DELETE FROM evaluer WHERE id_plat = @p AND id_utilisateur = @c", new { p = idPlat, c = idClient });
        return n == 0 ? Results.NotFound(new { error = "aucune évaluation pour ce client et ce plat" }) : Results.NoContent();
    }

    private static async Task<IResult> EvaluerLivreur(NpgsqlDataSource db, EvalLivreurCreate b)
    {
        if (b.IdUtilisateurCuisinier is null || b.IdUtilisateurClient is null) return Results.BadRequest(new { error = "id_utilisateur_cuisinier et id_utilisateur_client requis" });
        if (!NoteValide(b.Note, out var note)) return Results.BadRequest(new { error = "note : 0 < note <= 5" });
        if (b.Commentaire is { Length: > 1000 }) return Results.BadRequest(new { error = "commentaire : 1000 caractères max" });
        try
        {
            await Db.ExecAsync(db,
                "INSERT INTO evaluation (id_utilisateur_cuisinier, id_utilisateur_client, note, commentaire) VALUES (@u, @c, @n, @t)",
                new { u = b.IdUtilisateurCuisinier.Value, c = b.IdUtilisateurClient.Value, n = note, t = b.Commentaire });
            return Results.Created("/api/evaluations/livreurs", new { id_utilisateur_cuisinier = b.IdUtilisateurCuisinier, id_utilisateur_client = b.IdUtilisateurClient, note });
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Results.Conflict(new { error = "ce client a déjà évalué ce livreur" });
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Results.BadRequest(new { error = "livreur ou client inexistant" });
        }
    }

    private static async Task<IResult> SupprimerEvalLivreur(NpgsqlDataSource db, int idCuisinier, int idClient)
    {
        int n = await Db.ExecAsync(db,
            "DELETE FROM evaluation WHERE id_utilisateur_cuisinier = @u AND id_utilisateur_client = @c", new { u = idCuisinier, c = idClient });
        return n == 0 ? Results.NotFound(new { error = "aucune évaluation pour ce client et ce livreur" }) : Results.NoContent();
    }

    // Les 5 plats les mieux notés, en MOYENNE des notes (l'ancienne version triait les notes individuelles).
    private static async Task<IResult> TopPlats(NpgsqlDataSource db) =>
        Results.Ok(await Db.RowsAsync(db,
            "SELECT p.id_plat, p.nom, ROUND(AVG(e.note), 2) AS note_moyenne, COUNT(*) AS nb_evaluations " +
            "FROM plats p JOIN evaluer e ON e.id_plat = p.id_plat " +
            "GROUP BY p.id_plat, p.nom ORDER BY note_moyenne DESC, p.id_plat LIMIT 5"));
}
