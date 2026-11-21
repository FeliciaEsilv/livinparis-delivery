using LivinParis.Api;
using Xunit;

namespace LivinParis.Tests;

public class MetroGraphTests
{
    private const string Header = "station_id\tstation\tprecedent\tsuivant\ttemps_entre_stations\ttemps_changement\tlongitude\tlatitude\tligne";

    // 1 - 2 - 3 sur la ligne "1" ; 2 - 4 sur la ligne "2" ; 9 est isolée.
    private static MetroGraph Petit() => MetroGraph.FromLines(new[]
    {
        Header,
        "1\tA\t\t2\t1\t1\t2.300\t48.850\t1",
        "2\tB\t1\t3\t1\t1\t2.310\t48.850\t1",
        "3\tC\t2\t\t1\t1\t2.320\t48.850\t1",
        "2\tB\t\t4\t1\t1\t2.310\t48.850\t2",
        "4\tD\t2\t\t1\t1\t2.310\t48.860\t2",
        "9\tIsolee\t\t\t1\t1\t2.400\t48.900\t5",
    });

    [Fact]
    public void Charge_les_stations_sans_doublon()
    {
        Assert.Equal(5, Petit().StationCount);
    }

    [Fact]
    public void Chemin_sur_une_seule_ligne_sans_changement()
    {
        var r = Petit().ShortestPath(1, 3);
        Assert.NotNull(r);
        Assert.Equal(new[] { 1, 2, 3 }, r!.Etapes.Select(e => e.StationId).ToArray());
        Assert.Equal(0, r.Changements);
        Assert.True(r.TempsTotal > 0);
    }

    [Fact]
    public void Chemin_avec_changement_de_ligne()
    {
        var r = Petit().ShortestPath(1, 4);
        Assert.NotNull(r);
        Assert.Equal(new[] { 1, 2, 4 }, r!.Etapes.Select(e => e.StationId).ToArray());
        Assert.Equal(1, r.Changements);
    }

    [Fact]
    public void Meme_station_donne_un_trajet_nul()
    {
        var r = Petit().ShortestPath(2, 2);
        Assert.NotNull(r);
        Assert.Equal(0, r!.TempsTotal);
        Assert.Single(r.Etapes);
    }

    [Fact]
    public void Station_inconnue_ou_non_reliee_donne_null()
    {
        var g = Petit();
        Assert.Null(g.ShortestPath(1, 404));
        Assert.Null(g.ShortestPath(1, 9));
    }

    [Fact]
    public void Recherche_par_nom_ignore_la_casse()
    {
        var res = Petit().Search("iSoL");
        Assert.Single(res);
        Assert.Equal(9, res[0].Id);
    }

    [Fact]
    public void Le_vrai_reseau_du_metro_se_charge()
    {
        string? racine = AppContext.BaseDirectory;
        string? fichier = null;
        while (racine != null)
        {
            var candidat = Path.Combine(racine, "src", "LivinParis.Api", "Data", "arcs.tsv");
            if (File.Exists(candidat)) { fichier = candidat; break; }
            racine = Directory.GetParent(racine)?.FullName;
        }
        Assert.NotNull(fichier);

        var g = MetroGraph.LoadFromFile(fichier!);
        Assert.True(g.StationCount >= 200, $"stations chargées : {g.StationCount}");
        var r = g.ShortestPath(1, 2); // Porte Maillot -> Argentine, voisines sur la ligne 1
        Assert.NotNull(r);
        Assert.Equal(0, r!.Changements);
    }
}
