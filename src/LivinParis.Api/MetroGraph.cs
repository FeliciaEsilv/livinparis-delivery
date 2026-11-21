using System.Globalization;

namespace LivinParis.Api;

public sealed record Station(int Id, string Nom, double Longitude, double Latitude);
public sealed record PathStep(int StationId, string Nom, string? Ligne);
public sealed record PathResult(int DepartId, int ArriveeId, int TempsTotal, int Changements, IReadOnlyList<PathStep> Etapes);

/// <summary>
/// Réseau du métro parisien (ex-classes Graphe / Noeud / Lien) chargé depuis Data/arcs.tsv.
/// Un identifiant = une station physique ; les correspondances sont les stations partagées par plusieurs lignes.
/// Le coût d'un arc reprend ta formule d'origine : distance (haversine, km) arrondie + 1.
/// </summary>
public sealed class MetroGraph
{
    private readonly record struct Edge(int To, int Cost, string Ligne);

    private readonly Dictionary<int, Station> _stations = new();
    private readonly Dictionary<int, List<Edge>> _adj = new();

    public int StationCount => _stations.Count;

    public static string DefaultPath() =>
        Environment.GetEnvironmentVariable("METRO_DATA_PATH")
        ?? Path.Combine(AppContext.BaseDirectory, "Data", "arcs.tsv");

    public static MetroGraph LoadFromFile(string path) => FromLines(File.ReadLines(path));

    public static MetroGraph FromLines(IEnumerable<string> lines)
    {
        var g = new MetroGraph();
        var raw = new List<(int A, int B, string Ligne)>();
        bool header = true;

        foreach (var line in lines)
        {
            if (header) { header = false; continue; }
            if (string.IsNullOrWhiteSpace(line)) continue;

            var c = line.Split('\t');
            if (c.Length < 9) throw new FormatException($"Ligne TSV invalide : {line}");

            int id = int.Parse(c[0], NumberStyles.Integer, CultureInfo.InvariantCulture);
            double lon = double.Parse(c[6], NumberStyles.Float, CultureInfo.InvariantCulture);
            double lat = double.Parse(c[7], NumberStyles.Float, CultureInfo.InvariantCulture);
            string ligne = c[8].Trim();

            if (!g._stations.ContainsKey(id))
            {
                g._stations[id] = new Station(id, c[1], lon, lat);
                g._adj[id] = new List<Edge>();
            }
            if (int.TryParse(c[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var prev)) raw.Add((id, prev, ligne));
            if (int.TryParse(c[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var next)) raw.Add((id, next, ligne));
        }

        var seen = new HashSet<(int, int, string)>();
        foreach (var (a, b, ligne) in raw)
        {
            if (!g._stations.ContainsKey(a) || !g._stations.ContainsKey(b)) continue;
            if (!seen.Add((Math.Min(a, b), Math.Max(a, b), ligne))) continue; // arc déjà vu depuis l'autre extrémité
            int cost = Cost(g._stations[a], g._stations[b]);
            g._adj[a].Add(new Edge(b, cost, ligne));
            g._adj[b].Add(new Edge(a, cost, ligne));
        }
        return g;
    }

    private static int Cost(Station s1, Station s2)
    {
        const double R = 6371.0;
        double rad = Math.PI / 180.0;
        double dLat = (s2.Latitude - s1.Latitude) * rad;
        double dLon = (s2.Longitude - s1.Longitude) * rad;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(s1.Latitude * rad) * Math.Cos(s2.Latitude * rad) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        double km = 2 * R * Math.Asin(Math.Sqrt(a));
        return (int)Math.Round(km) + 1;
    }

    public IReadOnlyList<Station> Search(string? nom, int limit = 50)
    {
        IEnumerable<Station> q = _stations.Values;
        if (!string.IsNullOrWhiteSpace(nom))
            q = q.Where(s => s.Nom.Contains(nom, StringComparison.OrdinalIgnoreCase));
        return q.OrderBy(s => s.Nom, StringComparer.Ordinal).Take(limit).ToList();
    }

    /// <summary>Plus court chemin (Dijkstra) ; null si une station est inconnue ou si elles ne sont pas reliées.</summary>
    public PathResult? ShortestPath(int from, int to)
    {
        if (!_stations.ContainsKey(from) || !_stations.ContainsKey(to)) return null;

        var dist = new Dictionary<int, int> { [from] = 0 };
        var prev = new Dictionary<int, (int Node, string Ligne)>();
        var pq = new PriorityQueue<int, int>();
        pq.Enqueue(from, 0);

        while (pq.TryDequeue(out int u, out int d))
        {
            if (d > dist[u]) continue;
            if (u == to) break;
            foreach (var e in _adj[u])
            {
                int nd = d + e.Cost;
                if (!dist.TryGetValue(e.To, out int cur) || nd < cur)
                {
                    dist[e.To] = nd;
                    prev[e.To] = (u, e.Ligne);
                    pq.Enqueue(e.To, nd);
                }
            }
        }
        if (!dist.ContainsKey(to)) return null;

        var chain = new List<(int Node, string? Ligne)>();
        int node = to;
        while (true)
        {
            chain.Add((node, prev.TryGetValue(node, out var p) ? p.Ligne : null));
            if (node == from) break;
            node = prev[node].Node;
        }
        chain.Reverse();

        int changements = 0;
        string? lignePrecedente = null;
        var etapes = new List<PathStep>();
        foreach (var (n, ligne) in chain)
        {
            if (ligne != null)
            {
                if (lignePrecedente != null && ligne != lignePrecedente) changements++;
                lignePrecedente = ligne;
            }
            etapes.Add(new PathStep(n, _stations[n].Nom, ligne));
        }
        return new PathResult(from, to, dist[to], changements, etapes);
    }
}
