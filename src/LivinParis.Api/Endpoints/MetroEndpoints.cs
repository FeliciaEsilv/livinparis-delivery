namespace LivinParis.Api.Endpoints;

/// <summary>Chemin de livraison dans le métro (ex-Graphe.Dijkstra / Interface.cheminLivraison).</summary>
public static class MetroEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/metro/stations", Stations);
        app.MapGet("/api/metro/chemin", Chemin);
    }

    private static IResult Stations(Lazy<MetroGraph> graphe, string? nom)
    {
        try { return Results.Ok(graphe.Value.Search(nom)); }
        catch (Exception) { return Results.Json(new { error = "réseau du métro indisponible" }, statusCode: StatusCodes.Status503ServiceUnavailable); }
    }

    private static IResult Chemin(Lazy<MetroGraph> graphe, int? depart, int? arrivee)
    {
        if (depart is null || arrivee is null) return Results.BadRequest(new { error = "parametres depart et arrivee (identifiants de station) requis" });
        MetroGraph g;
        try { g = graphe.Value; }
        catch (Exception) { return Results.Json(new { error = "réseau du métro indisponible" }, statusCode: StatusCodes.Status503ServiceUnavailable); }

        var chemin = g.ShortestPath(depart.Value, arrivee.Value);
        return chemin is null
            ? Results.NotFound(new { error = "station inconnue ou stations non reliées" })
            : Results.Ok(chemin);
    }
}
