using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using D2ST.Protocol;
using D2ST.Protocol.Dota;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace D2ST.Tests;

/// <summary>
/// Pins the HTTP surface the injected Steamworks shim talks to: PascalCase
/// member names, bearer-token auth, and the exchange/poll message envelope.
/// </summary>
public sealed class ShimContractTests : IClassFixture<ShimContractTests.Server>
{
    private readonly Server _server;

    public ShimContractTests(Server server)
    {
        _server = server;
    }

    [Fact]
    public async Task SteamSessionIssuesTokenAndIdentity()
    {
        using var client = _server.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/steam/session", new
        {
            AccountId = 0,
            SteamId = 76561197960265731UL,
            AppId = DotaApp.AppId,
            PersonaName = "neo",
            ClientInstanceId = "instance",
            ProcessRole = "client",
            UseActiveWebUser = false
        });

        response.EnsureSuccessStatusCode();
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();

        Assert.False(string.IsNullOrWhiteSpace((string?)body["AccessToken"]));
        Assert.False(string.IsNullOrWhiteSpace((string?)body["RefreshToken"]));
        Assert.Equal(76561197960265731UL, (ulong)body["User"]!["SteamId"]!);
        Assert.Equal("neo", (string?)body["User"]!["PersonaName"]);
    }

    [Fact]
    public async Task ExchangeRequiresBearerToken()
    {
        using var client = _server.CreateClient();

        var response = await client.PostAsJsonAsync("/api/gamecoordinator/exchange", new
        {
            AppId = DotaApp.AppId,
            MessageType = GcMsg.ClientHello,
            BodyBase64 = string.Empty,
            SourceJobId = ulong.MaxValue,
            SteamId = 0UL,
            GameServer = false
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ClientHelloExchangeReturnsWelcomeSequence()
    {
        using var client = _server.CreateClient();
        var token = await Logon(client, 76561197960265732UL, "trinity");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var codec = new GcProtoCodec();
        var response = await client.PostAsJsonAsync("/api/gamecoordinator/exchange", new
        {
            AppId = DotaApp.AppId,
            MessageType = GcMsg.ClientHello,
            BodyBase64 = Convert.ToBase64String(codec.Encode(new CMsgClientHello { Version = 3756 })),
            SourceJobId = 42UL,
            SteamId = 76561197960265732UL,
            GameServer = false
        });

        response.EnsureSuccessStatusCode();
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        var messages = body["Messages"]!.AsArray();

        Assert.True((bool)body["Handled"]!);
        Assert.Equal(3, messages.Count);
        Assert.Equal(GcMsg.ClientConnectionStatus, (uint)messages[0]!["MessageType"]!);
        Assert.Equal(GcMsg.ClientWelcome, (uint)messages[1]!["MessageType"]!);
        Assert.Equal(42UL, (ulong)messages[1]!["TargetJobId"]!);
        Assert.True((bool)messages[1]!["Protobuf"]!);
        Assert.Equal(DotaApp.AppId, (uint)messages[1]!["AppId"]!);

        var welcome = codec.Decode<CMsgClientWelcome>(
            Convert.FromBase64String((string)messages[1]!["PayloadBase64"]!));
        Assert.Equal(3756U, welcome.Version);
    }

    [Fact]
    public async Task ForeignAppIdIsNotHandled()
    {
        using var client = _server.CreateClient();
        var token = await Logon(client, 76561197960265733UL, "morpheus");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync("/api/gamecoordinator/exchange", new
        {
            AppId = 440U,
            MessageType = GcMsg.ClientHello,
            BodyBase64 = string.Empty,
            SourceJobId = ulong.MaxValue,
            SteamId = 76561197960265733UL,
            GameServer = false
        });

        response.EnsureSuccessStatusCode();
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        Assert.False((bool)body["Handled"]!);
        Assert.Empty(body["Messages"]!.AsArray());
    }

    private static async Task<string> Logon(HttpClient client, ulong steamId, string personaName)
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

    public sealed class Server : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"d2st-tests-{Guid.NewGuid():N}.db");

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
}
