using System.Globalization;
using Npgsql;

namespace LivinParis.Api;

/// <summary>
/// Paramètres de connexion PostgreSQL lus dans l'environnement (jamais dans le code).
/// Le mot de passe vient d'un FICHIER (POSTGRES_PASSWORD_FILE), monté en lecture seule par Compose.
/// </summary>
public sealed record DbSettings(string Host, int Port, string Database, string Username, string Password)
{
    public string ConnectionString => new NpgsqlConnectionStringBuilder
    {
        Host = Host,
        Port = Port,
        Database = Database,
        Username = Username,
        Password = Password,
        Pooling = true,
        MaxPoolSize = 10,
        Timeout = 5,          // secondes pour ouvrir une connexion
        CommandTimeout = 10,  // secondes par requête
    }.ConnectionString;

    public static DbSettings FromEnvironment(Func<string, string?> get)
    {
        string host = get("DATABASE_HOST") ?? "postgres";
        int port = int.TryParse(get("DATABASE_PORT"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var p) ? p : 5432;
        string db = get("POSTGRES_DB") ?? "delivery";
        string user = get("POSTGRES_USER") ?? "postgres";
        return new DbSettings(host, port, db, user, ReadPassword(get));
    }

    /// <summary>Fichier secret en priorité ; POSTGRES_PASSWORD (variable) seulement en secours de test.</summary>
    public static string ReadPassword(Func<string, string?> get)
    {
        string? file = get("POSTGRES_PASSWORD_FILE");
        if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
        {
            return File.ReadAllText(file).TrimEnd('\r', '\n');
        }
        return get("POSTGRES_PASSWORD") ?? string.Empty;
    }
}

public sealed record BuildInfo(string Application, string Version, string GitSha, string Environment)
{
    public static BuildInfo FromEnvironment(Func<string, string?> get) => new(
        "delivery-api",
        get("APP_VERSION") ?? "0.0.0-dev",
        get("GIT_SHA") ?? "local",
        get("APP_ENVIRONMENT") ?? "course-lab");
}
