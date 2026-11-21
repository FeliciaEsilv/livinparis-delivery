using LivinParis.Api;
using Xunit;

namespace LivinParis.Tests;

public class DbSettingsTests
{
    private static Func<string, string?> Env(Dictionary<string, string> d) => k => d.GetValueOrDefault(k);

    [Fact]
    public void Valeurs_par_defaut_alignees_sur_compose()
    {
        var s = DbSettings.FromEnvironment(Env(new()));
        Assert.Equal("postgres", s.Host);
        Assert.Equal(5432, s.Port);
        Assert.Equal("delivery", s.Database);
        Assert.Equal("postgres", s.Username);
        Assert.Equal(string.Empty, s.Password);
    }

    [Fact]
    public void Le_mot_de_passe_est_lu_dans_le_fichier_secret_sans_retour_a_la_ligne()
    {
        var f = Path.GetTempFileName();
        try
        {
            File.WriteAllText(f, "s3cret-value\n");
            var s = DbSettings.FromEnvironment(Env(new() { ["POSTGRES_PASSWORD_FILE"] = f, ["POSTGRES_PASSWORD"] = "ignore" }));
            Assert.Equal("s3cret-value", s.Password);
        }
        finally { File.Delete(f); }
    }

    [Fact]
    public void Variable_de_secours_utilisee_si_le_fichier_est_absent()
    {
        var s = DbSettings.FromEnvironment(Env(new() { ["POSTGRES_PASSWORD_FILE"] = "/n/existe/pas", ["POSTGRES_PASSWORD"] = "unused-td02-placeholder" }));
        Assert.Equal("unused-td02-placeholder", s.Password);
    }

    [Fact]
    public void La_chaine_de_connexion_cible_le_service_postgres()
    {
        var s = DbSettings.FromEnvironment(Env(new() { ["DATABASE_PORT"] = "5433" }));
        Assert.Contains("Host=postgres", s.ConnectionString);
        Assert.Contains("Port=5433", s.ConnectionString);
    }

    [Fact]
    public void BuildInfo_expose_le_sha_git()
    {
        var b = BuildInfo.FromEnvironment(Env(new() { ["GIT_SHA"] = new string('a', 40), ["APP_VERSION"] = "1.2.3" }));
        Assert.Equal("delivery-api", b.Application);
        Assert.Equal(new string('a', 40), b.GitSha);
        Assert.Equal("1.2.3", b.Version);
    }
}
