using Dapper;
using Npgsql;

namespace LivinParis.Api.Endpoints;

public sealed record LigneCreate(int? IdPlat, int? Quantite);
public sealed record CommandeCreate(string? MoyenPaiement, int? IdUtilisateur, List<LigneCreate>? Lignes);

/// <summary>Commandes (ex-classe Commandes). Création = commande + lignes + livraison + livreur, en UNE transaction.</summary>
public static class CommandesEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/commandes/{id:int}", Get);
        app.MapPost("/api/commandes", Create);
    }

    private static async Task<IResult> Get(NpgsqlDataSource db, int id)
    {
        var commande = await Db.RowsAsync(db,
            "SELECT id_commande, date_heure_commande, moyen_paiement, etat, id_livraison, id_utilisateur " +
            "FROM commandes WHERE id_commande = @id", new { id });
        if (commande.Count == 0) return Results.NotFound(new { error = "commande introuvable" });

        var lignes = await Db.RowsAsync(db,
            "SELECT l.numero_de_ligne, l.id_plat, p.nom, l.quantite, p.prix " +
            "FROM lignes_de_commande l JOIN plats p ON p.id_plat = l.id_plat " +
            "WHERE l.id_commande = @id ORDER BY l.numero_de_ligne", new { id });

        decimal total = 0m;
        foreach (var l in lignes) total += (decimal)l["prix"]! * (int)l["quantite"]!;

        object? prixLivraison = null;
        if (commande[0]["id_livraison"] is int idLivraison)
            prixLivraison = await Db.ScalarAsync<int?>(db, "SELECT prix_livraison FROM livraisons WHERE id_livraison = @idl", new { idl = idLivraison });

        return Results.Ok(new { commande = commande[0], lignes, total_plats = total, prix_livraison = prixLivraison });
    }

    private static async Task<IResult> Create(NpgsqlDataSource db, CommandeCreate b)
    {
        if (b.IdUtilisateur is null) return Results.BadRequest(new { error = "id_utilisateur (client) requis" });
        if (!string.Equals(b.MoyenPaiement, "CB", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(b.MoyenPaiement, "PayPal", StringComparison.OrdinalIgnoreCase))
            return Results.BadRequest(new { error = "moyen_paiement : CB ou PayPal" });
        if (b.Lignes is null || b.Lignes.Count == 0 || b.Lignes.Count > 50)
            return Results.BadRequest(new { error = "lignes : 1 à 50 lignes requises" });
        if (b.Lignes.Any(l => l.IdPlat is null || l.Quantite is null or <= 0))
            return Results.BadRequest(new { error = "chaque ligne : id_plat et quantite > 0" });

        await using var conn = await db.OpenConnectionAsync();

        bool clientActif = await conn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM clients c JOIN utilisateurs u ON u.id_utilisateur = c.id_utilisateur " +
            "WHERE c.id_utilisateur = @id AND lower(u.situation) = 'actif')", new { id = b.IdUtilisateur.Value });
        if (!clientActif) return Results.BadRequest(new { error = "client inexistant ou inactif" });

        // Chaque plat doit exister et être actif ; le livreur est le cuisinier du premier plat (comportement d'origine).
        int? livreur = null;
        foreach (var l in b.Lignes)
        {
            int? cuisinier = await conn.ExecuteScalarAsync<int?>(
                "SELECT id_utilisateur FROM plats WHERE id_plat = @p AND lower(situation) = 'actif'", new { p = l.IdPlat!.Value });
            if (cuisinier is null) return Results.BadRequest(new { error = $"plat {l.IdPlat} introuvable ou inactif" });
            livreur ??= cuisinier;
        }

        await using var tx = await conn.BeginTransactionAsync();
        int idCommande = await conn.ExecuteScalarAsync<int>(
            "INSERT INTO commandes (date_heure_commande, moyen_paiement, id_utilisateur, etat, id_livraison) " +
            "VALUES (LOCALTIMESTAMP, @paiement, @client, 'Valide', NULL) RETURNING id_commande",
            new { paiement = b.MoyenPaiement!.ToUpperInvariant() == "CB" ? "CB" : "PayPal", client = b.IdUtilisateur.Value }, tx);

        int numero = 1;
        foreach (var l in b.Lignes)
        {
            await conn.ExecuteAsync(
                "INSERT INTO lignes_de_commande (numero_de_ligne, id_commande, quantite, id_plat) VALUES (@n, @c, @q, @p)",
                new { n = numero++, c = idCommande, q = l.Quantite!.Value, p = l.IdPlat!.Value }, tx);
        }

        int idLivraison = await conn.ExecuteScalarAsync<int>(
            "INSERT INTO livraisons (date_heure_livraison, temps_livraison) VALUES (LOCALTIMESTAMP, 15) RETURNING id_livraison",
            transaction: tx);
        await conn.ExecuteAsync("INSERT INTO livrer (id_utilisateur, id_livraison) VALUES (@u, @l)",
            new { u = livreur!.Value, l = idLivraison }, tx);
        await conn.ExecuteAsync("UPDATE commandes SET id_livraison = @l WHERE id_commande = @c",
            new { l = idLivraison, c = idCommande }, tx);
        await tx.CommitAsync();

        return Results.Created($"/api/commandes/{idCommande}", new { id_commande = idCommande, id_livraison = idLivraison });
    }
}
