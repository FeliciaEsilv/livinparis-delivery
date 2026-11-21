using System.Text.Json;
using LivinParis.Api;
using LivinParis.Api.Endpoints;
using Npgsql;

// Mode sonde pour le HEALTHCHECK Docker : ne démarre pas le serveur.
if (args.Contains("--healthcheck"))
{
    return await HealthProbe.RunAsync();
}

var builder = WebApplication.CreateBuilder(args);

// JSON en snake_case : id_plat, git_sha, ... (identique aux noms de colonnes et au contrat de smoke.sh).
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

var db = DbSettings.FromEnvironment(Environment.GetEnvironmentVariable);
builder.Services.AddSingleton(NpgsqlDataSource.Create(db.ConnectionString));
builder.Services.AddSingleton(BuildInfo.FromEnvironment(Environment.GetEnvironmentVariable));
builder.Services.AddSingleton(new Lazy<MetroGraph>(() => MetroGraph.LoadFromFile(MetroGraph.DefaultPath())));

var app = builder.Build();

// Jamais de détail d'exception dans la réponse HTTP (il reste dans les logs du conteneur).
app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await ctx.Response.WriteAsJsonAsync(new { error = "internal_error" });
}));

HealthEndpoints.Map(app);
PlatsEndpoints.Map(app);
UsersEndpoints.Map(app);
CommandesEndpoints.Map(app);
EvaluationsEndpoints.Map(app);
StatistiquesEndpoints.Map(app);
MetroEndpoints.Map(app);

app.Run();
return 0;
