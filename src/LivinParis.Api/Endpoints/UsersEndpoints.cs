using Dapper;
using Npgsql;

namespace LivinParis.Api.Endpoints;

public sealed record UserCreate(string? MotDePasse, string? Nom, string? Prenom, string? Adresse, string? Telephone, string? Email, string? Statut);

/// <summary>Clients et cuisiniers (ex-classes Clients, Cuisiniers, Utilisateurs). Aucun mot de passe n'est jamais renvoyé.</summary>
public static class UsersEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/clients", ListClients);
        app.MapPost("/api/clients", CreateClient);
        app.MapDelete("/api/clients/{id:int}", DeactivateClient);
        app.MapGet("/api/clients/{id:int}/commandes", CommandesOfClient);

        app.MapGet("/api/cuisiniers", ListCuisiniers);
        app.MapPost("/api/cuisiniers", CreateCuisinier);
        app.MapDelete("/api/cuisiniers/{id:int}", DeactivateCuisinier);
    }

    private static async Task<IResult> ListClients(NpgsqlDataSource db) =>
        Results.Ok(await Db.RowsAsync(db,
            "SELECT c.id_utilisateur, u.nom, u.prenom, c.statut FROM clients c " +
            "JOIN utilisateurs u ON u.id_utilisateur = c.id_utilisateur " +
            "WHERE lower(u.situation) = 'actif' ORDER BY u.nom, c.id_utilisateur"));

    private static async Task<IResult> ListCuisiniers(NpgsqlDataSource db) =>
        Results.Ok(await Db.RowsAsync(db,
            "SELECT c.id_utilisateur, u.nom, u.prenom FROM cuisiniers c " +
            "JOIN utilisateurs u ON u.id_utilisateur = c.id_utilisateur " +
            "WHERE lower(u.situation) = 'actif' ORDER BY u.nom, c.id_utilisateur"));

    private static string? Validate(UserCreate b, bool isClient)
    {
        if (string.IsNullOrEmpty(b.MotDePasse) || b.MotDePasse.Length < 8 || b.MotDePasse.Length > 72) return "mot_de_passe : 8 à 72 caractères";
        if (string.IsNullOrWhiteSpace(b.Nom) || b.Nom.Length > 50) return "nom requis (50 caractères max)";
        if (string.IsNullOrWhiteSpace(b.Adresse) || b.Adresse.Length > 100) return "adresse requise (100 caractères max)";
        if (string.IsNullOrWhiteSpace(b.Telephone) || b.Telephone.Length > 50) return "telephone requis (50 caractères max)";
        if (string.IsNullOrWhiteSpace(b.Email) || !b.Email.Contains('@') || b.Email.Length > 100) return "email invalide";
        if (isClient && !string.Equals(b.Statut, "particulier", StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(b.Statut, "entreprise", StringComparison.OrdinalIgnoreCase)) return "statut : particulier ou entreprise";
        return null;
    }

    private static async Task<IResult> CreateClient(NpgsqlDataSource db, UserCreate b)
    {
        var err = Validate(b, isClient: true);
        if (err != null) return Results.BadRequest(new { error = err });

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        int id = await InsertUser(conn, tx, b);
        await conn.ExecuteAsync("INSERT INTO clients (id_utilisateur, statut) VALUES (@id, @statut)",
            new { id, statut = b.Statut!.ToLowerInvariant() }, tx);
        await tx.CommitAsync();
        return Results.Created($"/api/clients/{id}", new { id_utilisateur = id });
    }

    private static async Task<IResult> CreateCuisinier(NpgsqlDataSource db, UserCreate b)
    {
        var err = Validate(b, isClient: false);
        if (err != null) return Results.BadRequest(new { error = err });

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        int id = await InsertUser(conn, tx, b);
        await conn.ExecuteAsync("INSERT INTO cuisiniers (id_utilisateur) VALUES (@id)", new { id }, tx);
        await tx.CommitAsync();
        return Results.Created($"/api/cuisiniers/{id}", new { id_utilisateur = id });
    }

    // Le mot de passe est haché par PostgreSQL (pgcrypto, bcrypt) : jamais stocké en clair.
    private static Task<int> InsertUser(NpgsqlConnection conn, NpgsqlTransaction tx, UserCreate b) =>
        conn.ExecuteScalarAsync<int>(
            "INSERT INTO utilisateurs (mot_de_passe, nom, prenom, adresse, telephone, email) " +
            "VALUES (crypt(@mdp, gen_salt('bf')), @nom, @prenom, @adresse, @tel, @email) RETURNING id_utilisateur",
            new { mdp = b.MotDePasse, nom = b.Nom!.Trim(), prenom = b.Prenom?.Trim(), adresse = b.Adresse!.Trim(), tel = b.Telephone!.Trim(), email = b.Email!.Trim() },
            tx);

    private static async Task<IResult> DeactivateClient(NpgsqlDataSource db, int id)
    {
        int n = await Db.ExecAsync(db,
            "UPDATE utilisateurs SET situation = 'Inactif' WHERE id_utilisateur = @id " +
            "AND id_utilisateur IN (SELECT id_utilisateur FROM clients)", new { id });
        return n == 0 ? Results.NotFound(new { error = "client introuvable" }) : Results.NoContent();
    }

    private static async Task<IResult> DeactivateCuisinier(NpgsqlDataSource db, int id)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        int n = await conn.ExecuteAsync(
            "UPDATE utilisateurs SET situation = 'Inactif' WHERE id_utilisateur = @id " +
            "AND id_utilisateur IN (SELECT id_utilisateur FROM cuisiniers)", new { id }, tx);
        if (n == 0) return Results.NotFound(new { error = "cuisinier introuvable" });
        await conn.ExecuteAsync("UPDATE plats SET situation = 'Inactif' WHERE id_utilisateur = @id", new { id }, tx);
        await tx.CommitAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> CommandesOfClient(NpgsqlDataSource db, int id) =>
        Results.Ok(await Db.RowsAsync(db,
            "SELECT c.id_commande, c.date_heure_commande, c.etat, COALESCE(SUM(p.prix * l.quantite), 0) AS total_plats " +
            "FROM commandes c LEFT JOIN lignes_de_commande l ON l.id_commande = c.id_commande " +
            "LEFT JOIN plats p ON p.id_plat = l.id_plat WHERE c.id_utilisateur = @id " +
            "GROUP BY c.id_commande, c.date_heure_commande, c.etat ORDER BY c.id_commande", new { id }));
}
