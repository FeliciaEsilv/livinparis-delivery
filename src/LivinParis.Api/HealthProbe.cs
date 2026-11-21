namespace LivinParis.Api;

/// <summary>
/// Sonde utilisée par le HEALTHCHECK de l'image (l'image runtime n'a ni curl ni wget) :
/// "dotnet LivinParis.Api.dll --healthcheck" renvoie 0 si /healthz répond 200, sinon 1.
/// </summary>
public static class HealthProbe
{
    public static async Task<int> RunAsync()
    {
        string port = Environment.GetEnvironmentVariable("API_PORT") ?? "8000";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            var response = await http.GetAsync($"http://127.0.0.1:{port}/healthz");
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception)
        {
            return 1;
        }
    }
}
