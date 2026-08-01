using System.Text.Json;
using System.Net.Http.Json;
using D2ST.Protocol.Dota;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace D2ST.Tests;

/// <summary>
/// Boots the API against a throwaway SQLite file so each test class gets an
/// empty account/friend table instead of inheriting another class's players.
/// </summary>
public class D2stTestServer : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"d2st-tests-{Guid.NewGuid():N}.db");

    /// <summary>Runs the shim logon handshake and returns the bearer token.</summary>
    public static async Task<string> LogonAsync(HttpClient client, ulong steamId, string personaName)
    {
        var response = await client.PostAsJsonAsync("/api/auth/steam/session", new
        {
            AccountId = 0,
            SteamId = steamId,
            AppId = DotaApp.AppId,
            PersonaName = personaName,
            ClientInstanceId = "instance",
            ProcessRole = "client",
            UseActiveWebUser = false
        });

        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("AccessToken").GetString()!;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:D2st"] = $"Data Source={_databasePath}"
            }));

        return base.CreateHost(builder);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }
}
