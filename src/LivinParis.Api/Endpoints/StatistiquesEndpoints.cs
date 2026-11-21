using System.Globalization;
using Npgsql;

namespace LivinParis.Api.Endpoints;

/// <summary>Statistiques (ex-classe Statistiques). Les exports JSON/XML d'origine ne sont PAS portés : ils exposaient les mots de passe.</summary>
public static class StatistiquesEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/statistiques/livraisons-par-cuisinier", LivraisonsParCuisinier);
        app.MapGet("/api/statistiques/commandes", CommandesParPeriode);
        app.MapGet("/api/statistiques/commandes-par-client", CommandesParClientParPeriode);
        app.MapGet("/api/statistiques/commandes-par-nationalite", CommandesParNationalite);
        app.MapGet("/api/statistiques/moyenne-commandes", MoyenneCommandes);
        app.MapGet("/api/statistiques/moyenne-clients", MoyenneClients);
        app.MapGet("/api/statistiques/montant-cumule-clients", MontantCumule);
    }

    private static bool TryPeriode(string? debut, string? fin, out DateTime d1, out DateTime d2)
    {
        d1 = d2 = default;
        if (!DateOnly.TryParseExact(debut, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var a)) return false;
        if (!DateOnly.TryParseExact(fin, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var b)) return false;
        if (a > b) return false;
        d1 = a.ToDateTime(TimeOnly.MinValue);
        d2 = b.AddDays(1).ToDateTime(TimeOnly.MinValue); // borne haute exclusive : toute la journée "fin" est incluse
        return true;
    }

    private static readonly IResult BadPeriode = Results.BadRequest(new { error = "debut et fin au format yyyy-MM-dd, debut <= fin" });

    private static async Task<IResult> LivraisonsParCuisinier(NpgsqlDataSource db) =>
        Results.Ok(await Db.RowsAsync(db,
            "SELECT id_utilisateur, COUNT(*) AS nb_livraisons FROM livrer GROUP BY id_utilisateur ORDER BY id_utilisateur"));

    private static async Task<IResult> CommandesParPeriode(NpgsqlDataSource db, string? debut, string? fin)
    {
        if (!TryPeriode(debut, fin, out var d1, out var d2)) return BadPeriode;
        return Results.Ok(await Db.RowsAsync(db,
            "SELECT id_commande FROM commandes WHERE date_heure_commande >= @d1 AND date_heure_commande < @d2 ORDER BY id_commande",
            new { d1, d2 }));
    }

    private static async Task<IResult> CommandesParClientParPeriode(NpgsqlDataSource db, string? debut, string? fin)
    {
        if (!TryPeriode(debut, fin, out var d1, out var d2)) return BadPeriode;
        return Results.Ok(await Db.RowsAsync(db,
            "SELECT id_utilisateur, id_commande FROM commandes WHERE date_heure_commande >= @d1 AND date_heure_commande < @d2 " +
            "ORDER BY id_utilisateur, id_commande", new { d1, d2 }));
    }

    private static async Task<IResult> CommandesParNationalite(NpgsqlDataSource db, string? nationalite)
    {
        if (string.IsNullOrWhiteSpace(nationalite)) return Results.BadRequest(new { error = "nationalite requise" });
        return Results.Ok(await Db.RowsAsync(db,
            "SELECT DISTINCT c.id_commande, p.nationalite, c.id_utilisateur FROM lignes_de_commande l " +
            "JOIN commandes c ON c.id_commande = l.id_commande JOIN plats p ON p.id_plat = l.id_plat " +
            "WHERE lower(p.nationalite) = lower(@nat) ORDER BY c.id_commande", new { nat = nationalite }));
    }

    private static async Task<IResult> MoyenneCommandes(NpgsqlDataSource db)
    {
        decimal? moyenne = await Db.ScalarAsync<decimal?>(db,
            "SELECT ROUND(AVG(somme), 2) FROM (SELECT SUM(p.prix * l.quantite) AS somme FROM lignes_de_commande l " +
            "JOIN plats p ON p.id_plat = l.id_plat GROUP BY l.id_commande) AS requete_somme");
        return Results.Ok(new { moyenne_prix_commandes = moyenne, devise = "EUR" });
    }

    // Moyenne par client des commandes VALIDES (comparaison insensible à la casse : 'Valide' en base).
    private static async Task<IResult> MoyenneClients(NpgsqlDataSource db) =>
        Results.Ok(await Db.RowsAsync(db,
            "SELECT id_utilisateur, ROUND(AVG(somme_par_commande), 2) AS moyenne_par_commande FROM (" +
            "SELECT c.id_utilisateur, c.id_commande, SUM(p.prix * l.quantite) AS somme_par_commande " +
            "FROM lignes_de_commande l JOIN plats p ON p.id_plat = l.id_plat JOIN commandes c ON c.id_commande = l.id_commande " +
            "WHERE lower(c.etat) = 'valide' GROUP BY c.id_utilisateur, c.id_commande) AS s " +
            "GROUP BY id_utilisateur ORDER BY id_utilisateur"));

    private static async Task<IResult> MontantCumule(NpgsqlDataSource db) =>
        Results.Ok(await Db.RowsAsync(db,
            "SELECT c.id_utilisateur, SUM(p.prix * l.quantite) AS montant_cumule FROM plats p " +
            "JOIN lignes_de_commande l ON l.id_plat = p.id_plat JOIN commandes c ON c.id_commande = l.id_commande " +
            "GROUP BY c.id_utilisateur ORDER BY c.id_utilisateur"));
}
